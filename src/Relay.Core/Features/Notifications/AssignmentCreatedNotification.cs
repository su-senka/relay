namespace Relay.Core.Features.Notifications;

public sealed record AssignmentCreatedNotification(int AssignmentId)
{
    public const string MessageType = "AssignmentCreatedNotification";
}
