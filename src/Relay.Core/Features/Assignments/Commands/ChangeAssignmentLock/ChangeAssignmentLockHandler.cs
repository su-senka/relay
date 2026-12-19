using Relay.Core.Common.Messaging;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentLock;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Assignments.Commands.ChangeAssignmentLock;

public class ChangeAssignmentLockHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext)
    : IRequestHandler<ChangeAssignmentLockCommand, ChangeAssignmentLockResponse>
{
    public async Task<ChangeAssignmentLockResponse> Handle(
        ChangeAssignmentLockCommand request,
        CancellationToken cancellationToken)
    {
        var model = request.Request;
        var actor = currentUser.GetActor(new Guid(request.UserGuid));
        var nowUtc = DateTime.UtcNow;

        await using var tx = await unitOfWork.BeginTransactionAsync(cancellationToken);

        auditContext.Actor = actor;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(model.AssignmentId);
        unitOfWork.AssignmentRepository.SetOriginalRowVersion(assignment, model.RowVersion);

        var purgedForUsers = 0;

        switch (model.Action)
        {
            case LockAction.Lock:
                assignment.Lock(actor, nowUtc);

                // Locking is not enough on its own: pins and due-date subscriptions taken before
                // the lock would keep surfacing the subtree to people it now hides it from.
                var retained = await unitOfWork.AssignmentRepository.GetLockRetainedViewersAsync(
                    assignment.HierarchyPath, cancellationToken);
                purgedForUsers = await unitOfWork.AssignmentRepository.PurgeLockedSubtreeSubscriptionsAsync(
                    assignment.HierarchyPath, retained, cancellationToken);
                break;

            case LockAction.Unlock:
                // Pins and subscriptions are not restored: they were dropped, not remembered.
                assignment.Unlock(actor, nowUtc);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(request), model.Action, "Unknown lock action.");
        }

        try
        {
            await unitOfWork.AssignmentRepository.SaveChangesAsync();
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new AssignmentConcurrencyException(assignment.Id, ex);
        }

        return new ChangeAssignmentLockResponse
        {
            IsLocked = assignment.IsLocked,
            LockedAtUtc = assignment.LockedAtUtc,
            LockedByGuid = assignment.LockedByGuid,
            SubscriptionsPurgedForUsers = purgedForUsers,
        };
    }
}
