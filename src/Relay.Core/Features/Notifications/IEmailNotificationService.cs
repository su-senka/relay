namespace Relay.Core.Features.Notifications;

public interface IEmailNotificationService
{
    Task NotifyAssignmentCreatedAsync(int assignmentId, CancellationToken cancellationToken = default);

    // DATA-02: no overlapping runs, and no Hangfire retry (a retry would resend the mails of the earlier tasks).
    // Hangfire reads the filters from the interface method the recurring job is registered on.
    [Hangfire.DisableConcurrentExecution(timeoutInSeconds: 60)]
    [Hangfire.AutomaticRetry(Attempts = 0, OnAttemptsExceeded = Hangfire.AttemptsExceededAction.Fail)]
    Task NotifyAssignmentsDueAsync(CancellationToken cancellationToken = default);

    Task NotifyAttachmentAddedAsync(int assignmentId, string fileName, CancellationToken cancellationToken = default);

    Task NotifyCommentAddedAsync(int commentId, CancellationToken cancellationToken = default);

    /// <summary>"New comment", without the people the comment added by mentioning them.</summary>
    Task NotifyCommentAddedAsync(int commentId, IReadOnlyList<Guid> addedByMention, CancellationToken cancellationToken = default);

    /// <summary>The "Mention".</summary>
    Task NotifyMentionedAsync(int assignmentId, IReadOnlyList<Guid> mentioned, IReadOnlyList<Guid> addedByMention, Guid authorGuid,
        Relay.Core.Features.Mentions.MentionSource source, CancellationToken cancellationToken = default);

    Task NotifyReviewSubmittedAsync(int assignmentId, Guid actorGuid, string? note = null, CancellationToken cancellationToken = default);

    Task NotifyReviewRejectedAsync(int assignmentId, Guid actorGuid, string? note = null, CancellationToken cancellationToken = default);

    Task NotifyAssignmentSharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default);

    Task NotifyAssignmentUnsharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default);

    Task NotifyCascadeAsync(AssignmentCascadeNotification notification, CancellationToken cancellationToken = default);
}
