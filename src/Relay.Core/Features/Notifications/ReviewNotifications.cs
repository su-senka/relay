namespace Relay.Core.Features.Notifications;

public sealed record AssignmentReviewSubmittedNotification(int AssignmentId, Guid ActorGuid, string? Note = null)
{
    public const string MessageType = "AssignmentReviewSubmitted";
}

public sealed record AssignmentReviewRejectedNotification(int AssignmentId, Guid ActorGuid, string? Note = null)
{
    public const string MessageType = "AssignmentReviewRejected";
}
