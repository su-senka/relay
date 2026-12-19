using Relay.Core.Common.Messaging;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment;
using EditResultType = Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment.EditResultType;

namespace Relay.Core.Features.Assignments.Commands.EditAssignment;

public class EditAssignmentHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext,
    IAssignmentDomainService domainService)
    : IRequestHandler<EditAssignmentCommand, EditAssignmentResponse>
{
    public async Task<EditAssignmentResponse> Handle(EditAssignmentCommand request, CancellationToken cancellationToken)
    {
        var model = ToEditAssignmentRequestBo(request.Request, request.UserGuid);
        var actor = currentUser.GetActor(new Guid(model.AuthorGuid));
        var now = DateTime.UtcNow;

        auditContext.Actor = actor;

        await SaveAnyInexistentUsers(model);

        await using var tx = await unitOfWork.BeginTransactionAsync(cancellationToken);

        auditContext.Note = model.Note;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(model.Id);
        unitOfWork.AssignmentRepository.SetOriginalRowVersion(assignment, model.RowVersion);

        if ((State)model.State == State.Completed
            && await unitOfWork.AssignmentRepository.AnyUnclosedSubsAsync(assignment.Id))
        {
            throw new OpenChildrenException(assignment.Id);
        }

        var originalState = assignment.State;
        var originalPercent = assignment.PercentFinished;
        var changed = ApplyEdits(assignment, model, now);
        changed |= await ReconcileSectionsAsync(assignment, model);
        changed |= await ReconcileTagsAsync(assignment, model);

        if (!changed && !string.IsNullOrWhiteSpace(model.Note))
        {
            assignment.Raise(new AssignmentNoteAdded(assignment.Id));
            changed = true;
        }

        if (!changed)
            return new EditAssignmentResponse { ResultType = EditResultType.NoChangesMade };

        try
        {
            await unitOfWork.AssignmentRepository.SaveChangesAsync();

            if (assignment.State != originalState || assignment.PercentFinished != originalPercent)
                await domainService.RecomputeAncestorProgressAsync(assignment.HierarchyPath);

            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new AssignmentConcurrencyException(assignment.Id, ex);
        }

        return new EditAssignmentResponse { ResultType = EditResultType.Success };
    }

    private static bool ApplyEdits(Assignment a, EditAssignmentRequestBo m, DateTime now)
    {
        var before = a.DomainEvents.Count;

        ApplyScalars(a, m);
        ApplyStateAndProgress(a, m, now);
        ReconcilePeople(a, Relationship.Solver, ToDesiredPeople(m.SolverList));
        ReconcilePeople(a, Relationship.Coworker, ToDesiredPeople(m.NewCoworkers));
        ReconcilePeople(a, Relationship.Informed, ToDesiredPeople(m.NewInformed));

        return a.DomainEvents.Count > before;
    }

    private static void ApplyScalars(Assignment a, EditAssignmentRequestBo m)
    {
        if (a.Name.Trim() != m.Name.Trim())
            a.Rename(m.Name);

        if (!a.Description.Trim().Equals(m.Description.Trim(), StringComparison.Ordinal))
            a.ChangeDescription(m.Description);

        if (a.DateStarted.Date != m.DateStarted.Date
            || a.DateOfExpectedCompletion.Date != m.DateOfExpectedCompletion.Date)
            a.Reschedule(m.DateStarted, m.DateOfExpectedCompletion);

        if (m.Category is not null && a.CategoryId != m.Category.Id)
        {
            a.Raise(new AssignmentCategoryChanged(a.Id,
                a.CategoryId, a.Category?.Name, m.Category.Id, m.Category.Name));
            a.ChangeCategory(m.Category.Id);
        }

        if (!string.IsNullOrWhiteSpace(m.ResponsibleGuid)
            && Guid.TryParse(m.ResponsibleGuid, out var newResponsible)
            && a.ResponsibleGuid != newResponsible)
            a.AssignResponsible(newResponsible);
    }

    private static void ApplyStateAndProgress(Assignment a, EditAssignmentRequestBo m, DateTime now)
    {
        var requested = (State)m.State;
        var newPercent = m.PercentFinished;
        State newState;

        if (requested == State.Canceled)
        {
            newState = State.Canceled;
        }
        else if (a.State == State.InReview)
        {
            newState = State.InReview;
            newPercent = 100;
        }
        else if (a.State == State.Completed && newPercent < 100)
        {
            newState = State.Ongoing;
        }
        else if (a.State == State.Completed)
        {
            newState = State.Completed;
            newPercent = 100;
        }
        else
        {
            newState = State.Ongoing;
        }

        if (a.PercentFinished != newPercent)
            a.SetProgress(newPercent);

        if (a.State != newState)
        {
            a.Raise(new AssignmentStateChanged(a.Id, a.State, newState, IsSystemGenerated: false));
            a.ChangeState(newState, newState is State.Completed or State.Canceled ? now : null);
        }
    }

    private static Dictionary<Guid, string?> ToDesiredPeople(IEnumerable<EditAssignmentPersonRequestBo> people) =>
        people
            .GroupBy(p => new Guid(p.Guid))
            .ToDictionary(g => g.Key, g => (string?)g.First().DisplayName);

    private static void ReconcilePeople(
        Assignment a, Relationship relationship, Dictionary<Guid, string?> desired)
    {
        var current = a.AssignmentPeople
            .Where(p => p.Relationship == relationship)
            .Select(p => p.PersonGuid)
            .ToHashSet();

        foreach (var removed in current.Except(desired.Keys))
            a.UnassignPerson(removed, relationship);

        foreach (var added in desired.Keys.Except(current))
            a.AssignPerson(added, relationship, desired[added]);
    }

    private async Task SaveAnyInexistentUsers(EditAssignmentRequestBo requestBo)
    {
        List<string> allGuids = [];
        if (!string.IsNullOrWhiteSpace(requestBo.ResponsibleGuid))
            allGuids.Add(requestBo.ResponsibleGuid);
        allGuids.AddRange(requestBo.SolverList.Select(x => x.Guid));
        allGuids.AddRange(requestBo.NewCoworkers.Select(p => p.Guid));
        allGuids.AddRange(requestBo.NewInformed.Select(g => g.Guid));
        foreach (var guid in allGuids)
            await unitOfWork.PeopleRepository.TryCreateAsync(guid);
    }

    private async Task<bool> ReconcileSectionsAsync(
        Assignment a, EditAssignmentRequestBo m)
    {
        var desired = m.NewSections.ToDictionary(c => c.Id);
        var desiredIds = desired.Keys.ToHashSet();
        var current = a.Sections.ToDictionary(c => c.Id);
        var currentIds = current.Keys.ToHashSet();

        var removedIds = currentIds.Except(desiredIds).ToList();
        var addedIds = desiredIds.Except(currentIds).ToList();

        if (removedIds.Count == 0 && addedIds.Count == 0)
            return false;

        foreach (var id in removedIds)
        {
            var section = current[id];
            a.Raise(new SectionDetached(a.Id, section.Id, section.Name));
            a.RemoveSection(section);
        }

        foreach (var id in addedIds)
        {
            var info = desired[id];
            a.Raise(new SectionAttached(a.Id, id, info.Name));
            var section = await unitOfWork.SectionsRepository.GetByIdAsync(id);
            a.AddSection(section);
        }

        return true;
    }

    private async Task<bool> ReconcileTagsAsync(
        Assignment a, EditAssignmentRequestBo m)
    {
        var desiredNames = m.Tags
            .Select(t => t.Name.Trim())
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.ToLower())
            .Distinct()
            .ToList();

        var currentNames = a.Tags.Select(t => t.Name).ToHashSet();

        if (desiredNames.ToHashSet().SetEquals(currentNames))
            return false;

        var beforeNames = a.Tags.Select(t => t.Name).ToList();
        var desiredTags = await GetOrAddTagsAsync(desiredNames);

        a.Raise(new AssignmentTagsChanged(a.Id, beforeNames, desiredTags.Select(t => t.Name).ToList()));

        a.SetTags(desiredTags);

        return true;
    }

    private async Task<List<Tag>> GetOrAddTagsAsync(List<string> names)
    {
        var existing = await unitOfWork.TagRepository.GetTagsByNamesAsync(names);
        var existingNames = new HashSet<string>(existing.Select(t => t.Name));

        var newTags = names
            .Where(n => !existingNames.Contains(n))
            .Select(n => new Tag { Name = n })
            .ToList();

        return existing.Concat(newTags).ToList();
    }

    private static EditAssignmentRequestBo ToEditAssignmentRequestBo(EditAssignmentRequest request, string userGuid)
    {
        return new EditAssignmentRequestBo
        {
            Id = request.Id,
            Name = request.Name,
            State = (EditAssignmentStateRequestBo)request.State,
            DateStarted = request.DateStarted ?? DateTime.UtcNow,
            DateOfExpectedCompletion = request.DateOfExpectedCompletion ?? DateTime.UtcNow,
            PercentFinished = request.PercentFinished,
            Category = request.Category == null ? null : new EditAssignmentCategoryRequestBo
            {
                Id = request.Category.Id,
                Name = request.Category.Name
            },
            ResponsibleGuid = request.ResponsibleGuid,
            SolverList = request.SolverList.Select(s => new EditAssignmentPersonRequestBo
            {
                Guid = s.Guid,
                DisplayName = s.DisplayName
            }).ToList(),
            Description = request.Description,
            NewCoworkers = request.NewCoworkers.Select(c => new EditAssignmentPersonRequestBo
            {
                Guid = c.Guid,
                DisplayName = c.DisplayName
            }).ToList(),
            NewInformed = request.NewInformed.Select(i => new EditAssignmentPersonRequestBo
            {
                Guid = i.Guid,
                DisplayName = i.DisplayName
            }).ToList(),
            NewSections = request.NewSections.Select(c => new EditAssignmentSectionRequestBo
            {
                Id = c.Id,
                Name = c.Name
            }).ToList(),
            Tags = request.Tags.Select(t => new EditAssignmentTagRequestBo
            {
                Id = t.Id,
                Name = t.Name
            }).ToList(),
            Note = request.Note,
            AuthorGuid = userGuid,
            RowVersion = request.RowVersion
        };
    }
}
