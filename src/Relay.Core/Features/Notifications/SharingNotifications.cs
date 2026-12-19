namespace Relay.Core.Features.Notifications;

public sealed record AssignmentSharedNotification(int AssignmentId, int DepartmentId)
{
    public const string MessageType = "AssignmentSharedNotification";
}

public sealed record AssignmentUnsharedNotification(int AssignmentId, int DepartmentId)
{
    public const string MessageType = "AssignmentUnsharedNotification";
}
