using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Helpers;

namespace Relay.Core.Features.Assignments.Commands.CopyToNextYear;

public class CopyToNextYearHandler(IUnitOfWork unitOfWork, IAssignmentDomainService domainService)
    : IRequestHandler<CopyToNextYearCommand, TransferResult>
{
    public async Task<TransferResult> Handle(CopyToNextYearCommand request, CancellationToken cancellationToken)
    {
        var conflicts = new List<TransferConflict>();
        var overrides = new Dictionary<int, Assignment>();

        foreach (var item in request.Data.AssignmentsTransferDataBo)
        {
            var origin = await unitOfWork.AssignmentRepository.GetByIdAsync(item.Id);
            var newYear = origin.Year + 1;
            var targetCode = AssignmentCode.CarryToYear(origin.Code, newYear);

            var existing = await unitOfWork.AssignmentRepository
                .GetActivePrimaryByCodeAndYearAsync(targetCode, newYear, cancellationToken);
            if (existing is not null)
            {
                conflicts.Add(new TransferConflict(item.Id, targetCode, TransferConflictKind.ExistingTarget));
                overrides[item.Id] = existing;
                continue;
            }

            var primaryDepartmentId = origin.PrimaryDepartmentId;
            var number = AssignmentCode.PrimaryNumber(targetCode);
            if (await unitOfWork.ReservationsRepository.ExistsByNumberAndYearAsync(primaryDepartmentId, number, newYear, cancellationToken))
                conflicts.Add(new TransferConflict(item.Id, targetCode, TransferConflictKind.Reservation));
        }

        if (!request.Force)
            return new TransferResult(Executed: false, conflicts, []);

        await unitOfWork.BeginTransactionAsync();
        try
        {
            var transferred = new List<TransferredAssignment>();
            foreach (var item in request.Data.AssignmentsTransferDataBo)
            {
                if (overrides.TryGetValue(item.Id, out var existing))
                    await SoftDeleteSubtreeAsync(existing);

                await TransferSubtreeAsync(item, request.Data.AuthorGuid, null, transferred);
            }

            await unitOfWork.CommitTransactionAsync();
            return new TransferResult(Executed: true, conflicts, transferred);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    private async Task SoftDeleteSubtreeAsync(Assignment existingRoot)
    {
        var now = DateTime.UtcNow;

        var subtree = await unitOfWork.AssignmentRepository.GetFullHierarchyList(existingRoot);
        foreach (var node in subtree)
            node.SoftDelete(now);

        await unitOfWork.SaveChangesAsync();
    }

    private async Task TransferSubtreeAsync(
        AssignmentTransferItem item, Guid authorGuid, int? parentId, List<TransferredAssignment> transferred)
    {
        var created = await TransferAsync(item.Id, authorGuid, parentId);
        transferred.Add(new TransferredAssignment(item.Id, created.Id, created.Code));

        foreach (var child in item.ChildrenToTransfer)
            await TransferSubtreeAsync(child, authorGuid, created.Id, transferred);
    }

    private async Task<Assignment> TransferAsync(int originId, Guid authorGuid, int? parentId)
    {
        var original = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(originId);
        original.MarkTransferred();
        unitOfWork.AssignmentRepository.UpdateWithoutSave(original);

        await unitOfWork.PeopleRepository.TryCreateAsync(authorGuid.ToString());

        var newYear = original.Year + 1;

        var newAssignment = Assignment.Create(
            createdByGuid: authorGuid,
            name: original.Name,

            description: string.Empty,
            year: newYear,
            level: parentId is null ? 1 : original.Level,
            parentId: parentId,
            categoryId: original.CategoryId,
            dateStarted: new DateTime(newYear, 1, 1),
            dateOfExpectedCompletion: new DateTime(newYear, 12, 31),
            percentFinished: original.PercentFinished,
            dateCreated: DateTime.UtcNow,
            priority: original.Priority,
            responsibleGuid: original.ResponsibleGuid);

        foreach (var p in original.AssignmentPeople)
            newAssignment.AddParticipant(p.PersonGuid, p.Relationship);
        foreach (var u in original.AssignmentDepartments)
            newAssignment.AddDepartment(u.DepartmentId);
        foreach (var section in original.Sections)
            newAssignment.AddSection(section);

        var primaryDepartmentId = original.PrimaryDepartmentId;
        newAssignment.SetPrimaryDepartment(primaryDepartmentId);

        await domainService.BuildHierarchyPathAsync(newAssignment, parentId);

        var carriedCode = AssignmentCode.CarryToYear(original.Code, newYear);
        await domainService.GenerateCodeAsync(newAssignment, primaryDepartmentId, customCode: carriedCode);

        await unitOfWork.AssignmentRepository.AddWithoutSaveAsync(newAssignment);
        await unitOfWork.SaveChangesAsync();

        newAssignment.SetTransferredFrom(original.Id);
        unitOfWork.AssignmentRepository.UpdateWithoutSave(newAssignment);

        return newAssignment;
    }
}
