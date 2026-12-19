using Relay.Core.Common.Messaging;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;

namespace Relay.Core.Features.Assignments.Commands.ReviewAssignment;

public class ReviewAssignmentHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext)
    : IRequestHandler<ReviewAssignmentCommand, ReviewAssignmentResponse>
{
    public async Task<ReviewAssignmentResponse> Handle(ReviewAssignmentCommand request, CancellationToken cancellationToken)
    {
        var model = request.Request;
        var actor = currentUser.GetActor(new Guid(request.UserGuid));
        var now = DateTime.UtcNow;

        await using var tx = await unitOfWork.BeginTransactionAsync(cancellationToken);
        auditContext.Note = model.Note ?? string.Empty;

        auditContext.Actor = actor;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(model.Id);
        unitOfWork.AssignmentRepository.SetOriginalRowVersion(assignment, model.RowVersion);

        switch (model.Action)
        {
            case ReviewAction.Submit:
                await ApplySubmitAsync(assignment);
                break;
            case ReviewAction.Approve:
                ApplyApprove(assignment, now);
                break;
            case ReviewAction.Reject:
                ApplyReject(assignment);
                break;
            default:
                throw new InvalidReviewTransitionException(assignment.Id, assignment.State, model.Action.ToString());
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

        return new ReviewAssignmentResponse { NewState = (AssignmentState)assignment.State };
    }

    private async Task ApplySubmitAsync(Assignment assignment)
    {
        if (assignment.State != State.Ongoing)
            throw new InvalidReviewTransitionException(assignment.Id, assignment.State, "submitted for review");

        var hasChildren = await unitOfWork.AssignmentRepository.AnySubordinatesAsync(assignment.Id);
        if (hasChildren)
        {
            if (await unitOfWork.AssignmentRepository.AnyUnclosedSubsAsync(assignment.Id))
                throw new InvalidReviewTransitionException(assignment.Id, assignment.State, "submitted for review");
        }
        else if (assignment.PercentFinished != 100)
        {
            throw new InvalidReviewTransitionException(assignment.Id, assignment.State, "submitted for review");
        }

        assignment.SubmitForReview();
    }

    private static void ApplyApprove(Assignment assignment, DateTime now)
    {
        if (assignment.State != State.InReview)
            throw new InvalidReviewTransitionException(assignment.Id, assignment.State, "approved");

        assignment.Approve(now);
    }

    private static void ApplyReject(Assignment assignment)
    {
        if (assignment.State != State.InReview)
            throw new InvalidReviewTransitionException(assignment.Id, assignment.State, "rejected");

        assignment.Reject();
    }
}
