using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Assignments.Commands.CopyToNextYear;

/// <summary>
/// Moves assignments into the next year as copies. A task carries its number over when it is free
/// there; when a live task already holds it, the copy is renumbered (never overwritten) and its moved
/// sub-tasks follow the new code. Without <see cref="CopyToNextYearCommand.Force"/> it only reports
/// what the move would renumber or which reservations it would use up.
/// </summary>
public class CopyToNextYearHandler(
    IUnitOfWork unitOfWork,
    IAssignmentDomainService domainService,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext)
    : IRequestHandler<CopyToNextYearCommand, TransferResult>
{
    /// <summary>One task to move, with the number it gets and the sub-tasks that go under it.</summary>
    private sealed record Planned(
        Assignment Origin, string CarriedCode, string Code, Assignment? ParentCopy, List<Planned> Children);

    /// <summary>Numbers handed out by this request but not yet saved, per parent code ("5 27", "5 27 013").</summary>
    private readonly Dictionary<string, HashSet<int>> _claimed = [];

    public async Task<TransferResult> Handle(CopyToNextYearCommand request, CancellationToken cancellationToken)
    {
        var items = request.Data.AssignmentsTransferDataBo.ToList();

        if (!request.Force)
        {
            var (_, notices) = await PlanAsync(items, cancellationToken);
            return new TransferResult(Executed: false, notices, []);
        }

        await unitOfWork.BeginTransactionAsync();
        try
        {
            await unitOfWork.AcquireAllocationLockAsync();

            // Planned again inside the lock: the check ran outside it, and a number may have gone since.
            var (plan, done) = await PlanAsync(items, cancellationToken);
            auditContext.Actor = currentUser.GetActor(request.Data.AuthorGuid);

            // Read before any copy exists, so a copy links only to old-year tasks: A↔B moved together gives A'↔B and B'↔A, never A'↔B'.
            var links = await unitOfWork.AssignmentRepository.GetLinkEndsAsync(
                plan.SelectMany(Flatten).Select(n => n.Origin.Id).ToList(), cancellationToken);

            var transferred = new List<TransferredAssignment>();
            foreach (var node in plan)
                await TransferSubtreeAsync(node, request.Data.AuthorGuid, node.ParentCopy?.Id, transferred);

            await CarryLinksAsync(links, transferred, request.Data.AuthorGuid);

            await unitOfWork.CommitTransactionAsync();
            return new TransferResult(Executed: true, done, transferred);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    private async Task<(List<Planned> Plan, List<TransferNotice> Notices)> PlanAsync(
        List<AssignmentTransferItem> items, CancellationToken ct)
    {
        _claimed.Clear();
        var plan = new List<Planned>();
        var notices = new List<TransferNotice>();

        foreach (var item in items)
        {
            var origin = await unitOfWork.AssignmentRepository.GetByIdAsync(item.Id);
            if (origin.IsTransfered)
                throw new TransferNotAllowedException(origin.Id, "The task is already carried over to the next year.");

            // A sub-task left behind goes under its parent's copy, so the parent must have moved.
            Assignment? parentCopy = null;
            if (origin.ParentId is int parentId)
            {
                parentCopy = await unitOfWork.AssignmentRepository.GetTransferredCopyAsync(parentId, ct)
                    ?? throw new TransferNotAllowedException(origin.Id,
                        "A sub-task can be carried over only once its parent task is in the next year.");
            }

            plan.Add(await PlanNodeAsync(item, origin, parentCopy?.Code, parentCopy, notices, ct));
        }

        return (plan, notices);
    }

    private async Task<Planned> PlanNodeAsync(
        AssignmentTransferItem item, Assignment origin, string? parentCode, Assignment? parentCopy,
        List<TransferNotice> notices, CancellationToken ct)
    {
        var newYear = origin.Year + 1;
        var carried = AssignmentCode.CarryToYear(origin.Code, newYear);

        string code;
        if (parentCode is null)
        {
            var number = AssignmentCode.PrimaryNumber(carried);
            if (!(await TakenUnderAsync(AssignmentCode.Parent(carried))).Contains(number))
            {
                code = carried;
                if (await unitOfWork.ReservationsRepository.ExistsByNumberAndYearAsync(origin.PrimaryDepartmentId, number, newYear, ct))
                    notices.Add(new TransferNotice(origin.Id, origin.Code, code, TransferNoticeKind.Reservation));
            }
            else
            {
                // The first free number, as a new task would get: live numbers and reservations skipped.
                var department = await unitOfWork.DepartmentRepository.GetByIdAsync(origin.PrimaryDepartmentId);
                var prefix = $"{department.Code} {newYear.ToString()[^2..]}";
                var free = await unitOfWork.AssignmentRepository.GetFirstUnusedPrimaryNumberAsync(
                    newYear, origin.PrimaryDepartmentId, _claimed.GetValueOrDefault(prefix));
                code = AssignmentCode.Under(prefix, free);
            }
        }
        else
        {
            // Under the parent's new code; the next free number when its own is taken there.
            var own = AssignmentCode.LastNumber(origin.Code);
            var taken = await TakenUnderAsync(parentCode);
            code = AssignmentCode.Under(parentCode, taken.Contains(own) ? taken.Max() + 1 : own);
        }

        _claimed.TryAdd(AssignmentCode.Parent(code), []);
        _claimed[AssignmentCode.Parent(code)].Add(AssignmentCode.LastNumber(code));
        if (code != carried)
            notices.Add(new TransferNotice(origin.Id, origin.Code, code, TransferNoticeKind.Renumbered));

        var children = new List<Planned>();
        foreach (var child in item.ChildrenToTransfer)
        {
            var childOrigin = await unitOfWork.AssignmentRepository.GetByIdAsync(child.Id);
            // Only a real sub-task of this task goes along (SEC-01): any other id would be copied and flagged.
            if (childOrigin.ParentId != origin.Id)
                throw new TransferNotAllowedException(childOrigin.Id, "The sub-task isn't under the task being carried over.");
            if (childOrigin.IsTransfered)
                throw new TransferNotAllowedException(childOrigin.Id, "The sub-task is already carried over to the next year.");
            children.Add(await PlanNodeAsync(child, childOrigin, code, null, notices, ct));
        }

        return new Planned(origin, carried, code, parentCopy, children);
    }

    private static IEnumerable<Planned> Flatten(Planned node) => node.Children.SelectMany(Flatten).Prepend(node);

    /// <summary>
    /// Each copy keeps its origin's "Related to" links, to the same old-year tasks; both histories
    /// say so, as a system change.
    /// </summary>
    private async Task CarryLinksAsync(
        List<(int AssignmentId, int OtherId)> links, List<TransferredAssignment> transferred, Guid authorGuid)
    {
        if (links.Count == 0)
            return;

        var copies = transferred.ToDictionary(t => t.OriginId);
        var now = DateTime.UtcNow;
        foreach (var (originId, otherId) in links)
        {
            if (!copies.TryGetValue(originId, out var copy))
                continue;

            var other = await unitOfWork.AssignmentRepository.GetByIdAsync(otherId);
            var origin = await unitOfWork.AssignmentRepository.GetByIdAsync(originId);
            unitOfWork.AssignmentRepository.AddLink(AssignmentLink.Create(copy.NewId, otherId, authorGuid, now));
            auditContext.Raise(new AssignmentLinked(copy.NewId, otherId, other.Code, other.Name, IsSystemGenerated: true));
            auditContext.Raise(new AssignmentLinked(otherId, copy.NewId, copy.Code, origin.Name, IsSystemGenerated: true));
        }

        await unitOfWork.SaveChangesAsync();
    }

    /// <summary>Numbers under a code that live tasks hold or this request has handed out.</summary>
    private async Task<HashSet<int>> TakenUnderAsync(string code)
    {
        var taken = (await unitOfWork.AssignmentRepository.GetNumbersUnderCodeAsync(code)).ToHashSet();
        if (_claimed.TryGetValue(code, out var claimed))
            taken.UnionWith(claimed);
        return taken;
    }

    private async Task TransferSubtreeAsync(
        Planned node, Guid authorGuid, int? parentId, List<TransferredAssignment> transferred)
    {
        var created = await TransferAsync(node, authorGuid, parentId);
        transferred.Add(new TransferredAssignment(node.Origin.Id, created.Id, created.Code));

        foreach (var child in node.Children)
            await TransferSubtreeAsync(child, authorGuid, created.Id, transferred);
    }

    private async Task<Assignment> TransferAsync(Planned node, Guid authorGuid, int? parentId)
    {
        var original = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(node.Origin.Id);
        original.MarkTransferred();
        unitOfWork.AssignmentRepository.UpdateWithoutSave(original);

        await unitOfWork.PeopleRepository.TryCreateAsync(authorGuid.ToString());

        var newYear = original.Year + 1;

        var newAssignment = Assignment.Create(
            createdByGuid: authorGuid,
            name: original.Name,
            description: original.Description,
            year: newYear,
            level: 0, // set from the hierarchy path below
            parentId: parentId,
            categoryId: original.CategoryId,
            dateStarted: new DateTime(newYear, 1, 1),
            dateOfExpectedCompletion: new DateTime(newYear, 12, 31),
            // A new year's work starts from nothing; the old year keeps its own progress.
            percentFinished: 0,
            dateCreated: DateTime.UtcNow,
            responsibleGuid: original.ResponsibleGuid);

        foreach (var p in original.AssignmentPeople)
            newAssignment.AddParticipant(p.PersonGuid, p.Relationship);
        foreach (var u in original.AssignmentDepartments)
            newAssignment.AddDepartment(u.DepartmentId);
        foreach (var section in original.Sections)
            newAssignment.AddSection(section);
        newAssignment.SetTags(original.Tags);

        var primaryDepartmentId = original.PrimaryDepartmentId;
        newAssignment.SetPrimaryDepartment(primaryDepartmentId);

        await domainService.BuildHierarchyPathAsync(newAssignment, parentId);
        await domainService.GenerateCodeAsync(newAssignment, primaryDepartmentId, customCode: node.Code);

        await unitOfWork.AssignmentRepository.AddWithoutSaveAsync(newAssignment);
        await unitOfWork.SaveChangesAsync();

        // A locked task stays locked next year (SEC-01). A task under a locked ancestor is locked
        // itself, unless its copy already sits under a locked copy.
        if (await unitOfWork.AssignmentRepository.IsUnderLockAsync(original.Id)
            && !(parentId is int copyParentId && await unitOfWork.AssignmentRepository.IsUnderLockAsync(copyParentId)))
        {
            newAssignment.Lock(original.LockedByGuid ?? authorGuid, DateTime.UtcNow);
        }

        newAssignment.SetTransferredFrom(original.Id);
        unitOfWork.AssignmentRepository.UpdateWithoutSave(newAssignment);

        if (node.Code != node.CarriedCode)
            auditContext.Raise(new AssignmentTransferredIn(newAssignment.Id, original.Code, node.Code));

        // A sub-task moved on its own joins a copy that is already there: the copy records it and
        // its % takes the new one in.
        if (node.ParentCopy is { } parentCopy)
        {
            auditContext.Raise(new SubAssignmentCreated(parentCopy.Id, newAssignment.Code, newAssignment.Name));
            await domainService.RecomputeAncestorProgressAsync(newAssignment.HierarchyPath);
        }

        // The carried number may have been reserved for next year: the moved task now holds it, so the
        // reservation is marked used by it and can't be handed out again.
        if (parentId is null && node.Code == node.CarriedCode)
        {
            var number = AssignmentCode.PrimaryNumber(node.Code);
            if (await unitOfWork.ReservationsRepository.ExistsByNumberAndYearAsync(primaryDepartmentId, number, newYear))
            {
                var reservation = await unitOfWork.ReservationsRepository.GetReservationByNumberAndYearAsync(primaryDepartmentId, number, newYear);
                reservation.AssignmentId = newAssignment.Id;
                await unitOfWork.ReservationsRepository.UpdateMultipleReservedNumbersAsync([reservation]);
            }
        }

        await unitOfWork.SaveChangesAsync();
        return newAssignment;
    }
}
