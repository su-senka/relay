using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Assignments.Commands.DeleteAssignment;

/// <summary>
/// Delete is a soft delete of the task and its whole subtree, in one
/// transaction. Rows, files, links, comments and history stay; <c>DeletedAtUtc</c> hides them, frees the
/// number for reuse (filtered unique index) and the reservations they used.
/// </summary>
public class DeleteAssignmentHandler(
    IUnitOfWork unitOfWork,
    IAssignmentDomainService domainService,
    IAuditContext auditContext) : IRequestHandler<DeleteAssignmentCommand>
{
    public async Task Handle(DeleteAssignmentCommand request, CancellationToken cancellationToken)
    {
        await using var tx = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(request.Id);
        var deletedNodePath = assignment.HierarchyPath;
        var subtree = await unitOfWork.AssignmentRepository.GetSubtreeTrackedAsync(deletedNodePath);

        if (assignment.ParentId is int parentId)
        {
            auditContext.Raise(new SubAssignmentDeleted(
                parentId, assignment.Code, assignment.Name));
        }

        var now = DateTime.UtcNow;
        foreach (var node in subtree)
            node.SoftDelete(now);
        await unitOfWork.ReservationsRepository.ReleaseForAssignmentsAsync(subtree.Select(n => n.Id).ToList());
        await unitOfWork.SaveChangesAsync();

        await domainService.RecomputeAncestorProgressAsync(deletedNodePath);

        await tx.CommitAsync(cancellationToken);
    }
}
