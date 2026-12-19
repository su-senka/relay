using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Assignments.Validation;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Core.Features.Assignments.Commands.InlineEdit;

/// <summary>
/// What every inline edit does around its own change: load the task
/// fresh, apply, save in one transaction, recompute the ancestors' progress when state or progress
/// moved, and answer with the new row version. The change is raised on the aggregate, so the row
/// is stamped and its version checked and bumped (phase 0): a write that lands between this
/// read and this save is a 409, never a silent overwrite.
/// </summary>
public sealed class InlineEditSession(
    IUnitOfWork unitOfWork,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext,
    IAssignmentDomainService domainService,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IOptions<EmailNotificationOptions> mailOptions)
{
    public IUnitOfWork UnitOfWork => unitOfWork;

    /// <param name="apply">Changes the tracked task; raises nothing when there is nothing to change.</param>
    /// <param name="people">People the change brings in: stored first, as every assignment person must exist.</param>
    public async Task<byte[]> RunAsync(
        int assignmentId,
        Func<Assignment, Task> apply,
        CancellationToken cancellationToken,
        string? note = null,
        IEnumerable<Guid>? people = null)
    {
        foreach (var guid in people ?? [])
            await unitOfWork.PeopleRepository.TryCreateAsync(guid.ToString());

        auditContext.Actor = currentUser.GetActor();
        auditContext.Note = note;
        // Several quick edits by one person on one task go out as one e-mail.
        auditContext.CoalesceEditNotifications = TimeSpan.FromSeconds(mailOptions.Value.EditCoalesceSeconds);

        await using var tx = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);
        var (state, percent) = (assignment.State, assignment.PercentFinished);

        await apply(assignment);

        if (assignment.DomainEvents.Count == 0 && !string.IsNullOrWhiteSpace(note))
            assignment.Raise(new AssignmentNoteAdded(assignment.Id));
        if (assignment.DomainEvents.Count == 0)
        {
            auditContext.Note = null;
            auditContext.CoalesceEditNotifications = null;
            return assignment.RowVersion;
        }

        try
        {
            await unitOfWork.AssignmentRepository.SaveChangesAsync();
            if (assignment.State != state || assignment.PercentFinished != percent)
                await domainService.RecomputeAncestorProgressAsync(assignment.HierarchyPath);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new AssignmentConcurrencyException(assignment.Id, ex);
        }

        return assignment.RowVersion;
    }

    /// <summary>
    /// <see cref="RunAsync"/> over several tasks: all loaded, changed and saved in one transaction, so
    /// the batch lands whole or not at all. Each change is raised on its task,
    /// so history and notifications are exactly those of a single edit. No row-version compare: the
    /// server reads and writes in the same transaction.
    /// </summary>
    public async Task RunManyAsync(
        IReadOnlyList<int> assignmentIds,
        Func<Assignment, Task> apply,
        CancellationToken cancellationToken,
        IEnumerable<Guid>? people = null)
    {
        foreach (var guid in people ?? [])
            await unitOfWork.PeopleRepository.TryCreateAsync(guid.ToString());

        auditContext.Actor = currentUser.GetActor();
        auditContext.CoalesceEditNotifications = TimeSpan.FromSeconds(mailOptions.Value.EditCoalesceSeconds);

        await using var tx = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var loaded = new List<Assignment>();
        foreach (var id in assignmentIds)
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(id);
            await apply(assignment);
            loaded.Add(assignment);
        }

        if (loaded.All(a => a.DomainEvents.Count == 0))
        {
            auditContext.CoalesceEditNotifications = null;
            return;
        }

        try
        {
            await unitOfWork.AssignmentRepository.SaveChangesAsync();
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new AssignmentConcurrencyException(
                ex.Entries.Select(e => e.Entity).OfType<Assignment>().FirstOrDefault()?.Id ?? assignmentIds[0], ex);
        }
    }

    /// <summary>
    /// The Responsible, below the top level; who may change it is the authorizer's.
    /// Shared by the inline edit and by the sub-task change after a Solver change,
    /// so both record the same history entry with the AD names.
    /// </summary>
    public async Task ChangeResponsibleAsync(Assignment a, Guid? responsible)
    {
        if (a.ParentId is null)
            throw Refuse("responsibleGuid", AssignmentRules.ResponsibleBelowTopLevel);
        if (responsible is not Guid guid || guid == Guid.Empty)
            throw Refuse("responsibleGuid", AssignmentRules.ResponsibleRequired);

        a.AssignResponsible(guid, await NameOfAsync(a.ResponsibleGuid), await NameOfAsync(guid));
    }

    /// <summary>
    /// A name for the history at the time of the change: an audit record must not depend on AD
    /// still knowing the person. Null when AD does not return one; the history then looks it up.
    /// </summary>
    public async Task<string?> NameOfAsync(Guid guid)
    {
        if (guid == Guid.Empty)
            return null;
        var directoryPerson = await directory.GetPersonAsync(guid);
        return directoryPerson is null || directoryPerson.Email == "Not Found" ? null : personsMapper.ToPersonDto(directoryPerson).DisplayName;
    }

    /// <summary>A rule broken: a 400 with the field's message, as the form showed it.</summary>
    public static ValidationException Refuse(string field, string message)
        => new([new ValidationFailure(field, message)]);
}
