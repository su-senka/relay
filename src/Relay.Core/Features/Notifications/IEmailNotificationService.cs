namespace Relay.Core.Features.Notifications;

public interface IEmailNotificationService
{
    Task NotifyAssignmentCreatedAsync(int assignmentId, CancellationToken cancellationToken = default);

    Task NotifyAssignmentsDueAsync(CancellationToken cancellationToken = default);

    Task NotifyAttachmentAddedAsync(int assignmentId, string fileName, CancellationToken cancellationToken = default);

    Task NotifyCommentAddedAsync(int commentId, CancellationToken cancellationToken = default);

    Task NotifyReviewSubmittedAsync(int assignmentId, Guid actorGuid, CancellationToken cancellationToken = default);

    Task NotifyReviewRejectedAsync(int assignmentId, Guid actorGuid, CancellationToken cancellationToken = default);

    Task NotifyAssignmentSharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default);

    Task NotifyAssignmentUnsharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default);
}
