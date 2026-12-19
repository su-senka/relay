using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Validation;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Mentions;

namespace Relay.Core.Features.Assignments.Commands.InlineEdit;

/// <summary>
/// The detail page's inline edits, with the rules the edit form had:
/// one Solver, the roles exclude each other, at least one section, dates inside the parent and around
/// the sub-tasks, progress of a task with sub-tasks computed from them, position holder on the top level
/// and Responsible below it, a cancel carried to the open sub-tasks.
/// </summary>
public sealed class InlineEditHandler(
    InlineEditSession session,
    IRichRefNormalizer? refs = null,
    IMentionService? mentions = null,
    ICurrentUserAccessor? currentUser = null)
    : IRequestHandler<PatchAssignmentCommand, byte[]>,
      IRequestHandler<AddAssignmentPersonCommand, byte[]>,
      IRequestHandler<RemoveAssignmentPersonCommand, byte[]>,
      IRequestHandler<SetAssignmentSolverCommand, byte[]>,
      IRequestHandler<AddAssignmentTagCommand, byte[]>,
      IRequestHandler<RemoveAssignmentTagCommand, byte[]>,
      IRequestHandler<AddAssignmentSectionCommand, byte[]>,
      IRequestHandler<RemoveAssignmentSectionCommand, byte[]>
{
    private IUnitOfWork Db => session.UnitOfWork;

    public async Task<byte[]> Handle(PatchAssignmentCommand request, CancellationToken cancellationToken)
    {
        var r = request.Request;
        var description = r.Description is null ? null : RichHtmlPolicy.Sanitize(r.Description.To);
        if (description is not null && refs is not null)
            description = await refs.NormalizeAsync(description, request.Id, cancellationToken);

        // People newly mentioned in the Description: those not on the task join it as Pro
        // informaci in this same save, and all of them get the Mention after it.
        var author = currentUser?.GetActor() ?? Guid.Empty;
        string? before = null;
        IReadOnlyList<Guid> mentioned = [];
        IReadOnlyList<Guid> added = [];

        Guid[] people = [.. r.ResponsibleGuid?.To is Guid responsible ? [responsible] : Array.Empty<Guid>(),
            .. description is null || mentions is null ? [] : RichRefs.PersonGuids(description)];
        var rowVersion = await session.RunAsync(request.Id, async a =>
        {
            before = a.Description;
            await PatchAsync(a, r, description);
            if (description is not null && mentions is not null && a.Description == description)
            {
                mentioned = mentions.NewMentions(before, description, author);
                added = mentions.Outsiders(a, mentioned);
                await mentions.AddAsInformedAsync(a, added);
            }
        }, cancellationToken, r.Note, people);

        mentions?.EnqueueNotice(request.Id, mentioned, added, author, MentionSource.Description);
        return rowVersion;
    }

    private async Task PatchAsync(Assignment a, PatchAssignmentRequest r, string? description)
    {
        EnsureUnchangedMeanwhile(a, r, description);

        if (r.Name is { } name && a.Name.Trim() != name.To.Trim())
            a.Rename(name.To.Trim());

        if (description is not null && !a.Description.Trim().Equals(description.Trim(), StringComparison.Ordinal))
            a.ChangeDescription(description);

        if (r.DateStarted is not null || r.DateOfExpectedCompletion is not null)
            await RescheduleAsync(a, r.DateStarted?.To.Date ?? a.DateStarted.Date, r.DateOfExpectedCompletion?.To.Date ?? a.DateOfExpectedCompletion.Date);

        if (r.PercentFinished is { } percent && percent.To != a.PercentFinished)
            await SetProgressAsync(a, percent.To);

        if (r.State is { } state && (State)state.To != a.State)
            await ChangeStateAsync(a, (State)state.To);

        if (r.CategoryId is { } category && category.To != a.CategoryId)
            await ChangeCategoryAsync(a, category.To);

        if (r.PositionId is { } function && function.To != a.PositionId)
            await ChangePositionAsync(a, function.To);

        if (r.ResponsibleGuid is { } owner && owner.To != a.ResponsibleGuid)
            await session.ChangeResponsibleAsync(a, owner.To);
    }

    /// <summary>
    /// The compare of compare-and-set: each field sent must still hold the value the editor started
    /// from. One that already holds the new value is no conflict (two people made the same change).
    /// </summary>
    private static void EnsureUnchangedMeanwhile(Assignment a, PatchAssignmentRequest r, string? description)
    {
        var current = new Dictionary<string, object?>();
        void Check<T>(string field, FieldChange<T>? change, T value, Func<T, T, bool> same, object? shown = null)
        {
            if (change is not null && !same(change.From, value) && !same(change.To, value))
                current[field] = shown ?? value;
        }

        Check("name", r.Name, a.Name, (x, y) => x.Trim() == y.Trim());
        if (r.Description is not null)
            Check("description", r.Description with { To = description! }, a.Description, (x, y) => x.Trim() == y.Trim());
        Check("dateStarted", r.DateStarted, a.DateStarted, (x, y) => x.Date == y.Date);
        Check("dateOfExpectedCompletion", r.DateOfExpectedCompletion, a.DateOfExpectedCompletion, (x, y) => x.Date == y.Date);
        Check("percentFinished", r.PercentFinished, a.PercentFinished, (x, y) => x == y);
        Check("state", r.State, (AssignmentState)a.State, (x, y) => x == y);
        Check("categoryId", r.CategoryId, a.CategoryId, (x, y) => x == y);
        Check("positionId", r.PositionId, a.PositionId, (x, y) => x == y);
        Check("responsibleGuid", r.ResponsibleGuid, a.ResponsibleGuid, (x, y) => x == y);

        if (current.Count > 0)
            throw new AssignmentFieldConflictException(a.Id, current);
    }

    private async Task RescheduleAsync(Assignment a, DateTime start, DateTime due)
    {
        if (start == a.DateStarted.Date && due == a.DateOfExpectedCompletion.Date)
            return;
        if (due < start)
            throw InlineEditSession.Refuse("dateOfExpectedCompletion", AssignmentRules.DueBeforeStart);

        // The parent's dates contain the task, and the task's contain its sub-tasks.
        if (a.ParentId is int parentId && await Db.AssignmentRepository.GetScheduleAsync(parentId) is { } parent)
        {
            if (due > parent.DateOfExpectedCompletion.Date)
                throw InlineEditSession.Refuse("dateOfExpectedCompletion", AssignmentRules.DueAfterParent(parent.DateOfExpectedCompletion));
            if (start < parent.DateStarted.Date)
                throw InlineEditSession.Refuse("dateStarted", AssignmentRules.StartBeforeParent(parent.DateStarted));
        }

        var children = await Db.AssignmentRepository.GetChildSchedulesAsync(a.Id);
        if (children.MaxBy(c => c.DateOfExpectedCompletion) is { } latest && due < latest.DateOfExpectedCompletion.Date)
            throw InlineEditSession.Refuse("dateOfExpectedCompletion", AssignmentRules.DueBeforeChild(latest.Code, latest.DateOfExpectedCompletion));
        if (children.MinBy(c => c.DateStarted) is { } earliest && start > earliest.DateStarted.Date)
            throw InlineEditSession.Refuse("dateStarted", AssignmentRules.StartAfterChild(earliest.Code, earliest.DateStarted));

        a.Reschedule(start, due);
    }

    private async Task SetProgressAsync(Assignment a, int percent)
    {
        if (percent is < 0 or > 100)
            throw InlineEditSession.Refuse("percentFinished", AssignmentRules.PercentRange);
        if (await Db.AssignmentRepository.HasChildrenAsync(a.Id))
            throw InlineEditSession.Refuse("percentFinished", AssignmentRules.PercentFromSubtasks);
        if (a.State == State.InReview)
            throw InlineEditSession.Refuse("percentFinished", AssignmentRules.PercentInReview);

        var reopens = a.State == State.Completed && percent < 100;
        if (reopens)
            await EnsureParentOngoingAsync(a, "percentFinished");

        a.SetProgress(percent);
        // A completed task taken below 100 % is open again, as the edit form did it.
        if (reopens)
            a.TransitionTo(State.Ongoing, DateTime.UtcNow);
    }

    /// <summary>A sub-task is reopened only while its parent is Ongoing.</summary>
    private async Task EnsureParentOngoingAsync(Assignment a, string field)
    {
        // A sub-task the cascade canceled keeps its own answer: the domain refuses it as AncestorCanceledException.
        if (a.CanceledByAncestorId is null
            && a.ParentId is int parentId && await Db.AssignmentRepository.GetStateAsync(parentId) != State.Ongoing)
            throw InlineEditSession.Refuse(field, AssignmentRules.ParentNotOngoing);
    }

    /// <summary>Ongoing ↔ Canceled. In review and Completed come from the review.</summary>
    private async Task ChangeStateAsync(Assignment a, State to)
    {
        if (to is not (State.Ongoing or State.Canceled) || a.State is not (State.Ongoing or State.Canceled))
            throw InlineEditSession.Refuse("state", AssignmentRules.StateByReview);

        if (to == State.Ongoing)
            await EnsureParentOngoingAsync(a, "state");

        var from = a.State;
        var now = DateTime.UtcNow;
        a.TransitionTo(to, now);

        // Item 9c: a cancel carries the open sub-tasks along; reopening brings back exactly those.
        if (from == State.Ongoing && to == State.Canceled)
        {
            foreach (var d in await Db.AssignmentRepository.GetOpenDescendantsTrackedAsync(a.HierarchyPath))
                d.CancelWithAncestor(a, now);
        }
        else if (from == State.Canceled)
        {
            foreach (var d in await Db.AssignmentRepository.GetCanceledByAncestorTrackedAsync(a.Id))
                d.RestoreWithAncestor(a);
        }
    }

    private async Task ChangeCategoryAsync(Assignment a, int? categoryId)
    {
        if (categoryId is int wanted)
        {
            if (await Db.CategoriesRepository.GetDepartmentIdAsync(wanted) is not int departmentId)
                throw InlineEditSession.Refuse("categoryId", AssignmentRules.CategoryMissing);
            if (!a.AssignmentDepartments.Any(u => u.DepartmentId == departmentId))
                throw InlineEditSession.Refuse("categoryId", AssignmentRules.CategoryOutsideDepartments);
        }

        var category = categoryId is int id ? await Db.CategoriesRepository.GetByIdAsync(id) : null;
        a.Raise(new AssignmentCategoryChanged(a.Id, a.CategoryId, a.Category?.Name, category?.Id, category?.Name));
        a.ChangeCategory(category?.Id);
    }

    private async Task ChangePositionAsync(Assignment a, int? functionId)
    {
        if (a.ParentId is not null)
            throw InlineEditSession.Refuse("positionId", AssignmentRules.PositionTopLevelOnly);

        var function = functionId is int id
            ? await PositionGuard.LoadForAsync(Db.PositionsRepository, id, isTopLevel: true, a.PrimaryDepartmentId)
            : null;
        a.Raise(new AssignmentPositionChanged(a.Id,
            a.PositionId, a.Position is null ? null : PositionGuard.Label(a.Position),
            function?.Id, function is null ? null : PositionGuard.Label(function)));
        a.SetPosition(function?.Id);
    }

    public Task<byte[]> Handle(AddAssignmentPersonCommand request, CancellationToken cancellationToken)
        => session.RunAsync(request.Id, async a =>
        {
            if (request.Role is not (Relationship.Coworker or Relationship.Informed))
                throw InlineEditSession.Refuse("role", AssignmentRules.SolverIsSet);
            if (RoleOf(a, request.PersonGuid) is { } role)
            {
                if (role == request.Role)
                    return;
                throw InlineEditSession.Refuse("guid", AssignmentRules.OneRolePerPerson);
            }

            // The history label comes from AD, never from the client.
            a.AssignPerson(request.PersonGuid, request.Role, await session.NameOfAsync(request.PersonGuid));
        }, cancellationToken, people: [request.PersonGuid]);

    public Task<byte[]> Handle(RemoveAssignmentPersonCommand request, CancellationToken cancellationToken)
        => session.RunAsync(request.Id, async a =>
        {
            if (RoleOf(a, request.PersonGuid) != request.Role)
                return;
            // The last Solver can be replaced, not removed. A task from before the one-Solver
            // rule may drop its extra ones.
            if (request.Role == Relationship.Solver && a.AssignmentPeople.Where(p => p.Relationship == Relationship.Solver).Select(p => p.PersonGuid).Distinct().Count() <= 1)
                throw InlineEditSession.Refuse("guid", AssignmentRules.SolverRequired);

            a.UnassignPerson(request.PersonGuid, request.Role, await session.NameOfAsync(request.PersonGuid));
        }, cancellationToken);

    public Task<byte[]> Handle(SetAssignmentSolverCommand request, CancellationToken cancellationToken)
        => session.RunAsync(request.Id, async a =>
        {
            var role = RoleOf(a, request.PersonGuid);
            if (role is not null and not Relationship.Solver)
                throw InlineEditSession.Refuse("guid", AssignmentRules.OneRolePerPerson);

            var others = a.AssignmentPeople
                .Where(p => p.Relationship == Relationship.Solver && p.PersonGuid != request.PersonGuid)
                .Select(p => p.PersonGuid)
                .ToList();
            foreach (var other in others)
                a.UnassignPerson(other, Relationship.Solver, await session.NameOfAsync(other));
            if (role is null)
                a.AssignPerson(request.PersonGuid, Relationship.Solver, await session.NameOfAsync(request.PersonGuid));
        }, cancellationToken, people: [request.PersonGuid]);

    private static Relationship? RoleOf(Assignment a, Guid person)
        => a.AssignmentPeople.FirstOrDefault(p => p.PersonGuid == person)?.Relationship;

    public Task<byte[]> Handle(AddAssignmentTagCommand request, CancellationToken cancellationToken)
        => session.RunAsync(request.Id, async a =>
        {
            // Tags are stored lower case, as the edit form saved them.
            var name = request.Name.Trim().ToLowerInvariant();
            if (name.Length == 0)
                throw InlineEditSession.Refuse("name", AssignmentRules.TagRequired);
            if (a.Tags.Any(t => t.Name == name))
                return;

            var tag = (await Db.TagRepository.GetTagsByNamesAsync([name])).FirstOrDefault() ?? new Tag { Name = name };
            SetTags(a, [.. a.Tags, tag]);
        }, cancellationToken);

    public Task<byte[]> Handle(RemoveAssignmentTagCommand request, CancellationToken cancellationToken)
        => session.RunAsync(request.Id, a =>
        {
            if (a.Tags.Any(t => t.Id == request.TagId))
                SetTags(a, a.Tags.Where(t => t.Id != request.TagId).ToList());
            return Task.CompletedTask;
        }, cancellationToken);

    private static void SetTags(Assignment a, List<Tag> tags)
    {
        a.Raise(new AssignmentTagsChanged(a.Id, a.Tags.Select(t => t.Name).ToList(), tags.Select(t => t.Name).ToList()));
        a.SetTags(tags);
    }

    public Task<byte[]> Handle(AddAssignmentSectionCommand request, CancellationToken cancellationToken)
        => session.RunAsync(request.Id, async a =>
        {
            if (a.Sections.Any(c => c.Id == request.SectionId))
                return;

            var departments = await Db.SectionsRepository.GetDepartmentIdsAsync([request.SectionId]);
            if (!departments.TryGetValue(request.SectionId, out var departmentId))
                throw InlineEditSession.Refuse("sectionId", AssignmentRules.SectionMissing);
            if (!a.AssignmentDepartments.Any(u => u.DepartmentId == departmentId))
                throw InlineEditSession.Refuse("sectionId", AssignmentRules.SectionOutsideDepartments);

            var section = await Db.SectionsRepository.GetByIdAsync(request.SectionId);
            a.Raise(new SectionAttached(a.Id, section.Id, section.Name));
            a.AddSection(section);
        }, cancellationToken);

    public Task<byte[]> Handle(RemoveAssignmentSectionCommand request, CancellationToken cancellationToken)
        => session.RunAsync(request.Id, a =>
        {
            if (a.Sections.FirstOrDefault(c => c.Id == request.SectionId) is not { } section)
                return Task.CompletedTask;
            if (a.Sections.Count <= 1)
                throw InlineEditSession.Refuse("sectionId", AssignmentRules.SectionRequired);

            a.Raise(new SectionDetached(a.Id, section.Id, section.Name));
            a.RemoveSection(section);
            return Task.CompletedTask;
        }, cancellationToken);
}
