using Hangfire;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Notifications;

/// <summary>"Submitted for review" and "Sent back for rework".</summary>
public partial class EmailNotificationService
{
    public async Task NotifyReviewSubmittedAsync(
        int assignmentId, Guid actorGuid, string? note = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);
            var actor = await MapPersonBo(actorGuid);

            // The creator and the Responsible, and everyone who may approve it (ReviewApprovers: on top level the
            // position holder's current holder, and the deputies); not whoever sent it.
            var recipients = Recipients.Of(assignment).Add([assignment.CreatedByGuid]).Owner();
            if (await unitOfWork.AssignmentRepository.GetReviewApproversAsync(assignmentId) is { } approvers)
                recipients.Add(approvers.People());

            var emailData = BuildMinimalEditEmailData(assignment, actor.DisplayName, note ?? string.Empty);
            await SendAsync(recipients.Except(actorGuid).ToList(), NotificationType.AssignmentInReview,
                Subject(assignment, "Submitted for review"), assignment.Id, "AssignmentInReview", emailData, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send ReviewSubmitted notification for assignment {AssignmentId}", assignmentId);
            throw;
        }
    }

    public async Task NotifyReviewRejectedAsync(
        int assignmentId, Guid actorGuid, string? note = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);
            var actor = await MapPersonBo(actorGuid);

            var solvers = Recipients.Of(assignment).Roles(Relationship.Solver).Except(actorGuid).ToList();
            var emailData = BuildMinimalEditEmailData(assignment, actor.DisplayName, note ?? string.Empty);

            // Its own bell kind.
            await SendAsync(solvers, NotificationType.ReviewRejected, Subject(assignment, "Sent back for rework"),
                assignment.Id, "AssignmentReviewRejected", emailData, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send ReviewRejected notification for assignment {AssignmentId}", assignmentId);
            throw;
        }
    }
}
