namespace Relay.Core.Features.Notifications;

public sealed record AttachmentAddedNotification(int AssignmentId, string FileName)
{
    public const string MessageType = "AttachmentAddedNotification";
}
