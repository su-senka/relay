namespace Relay.Core.Features.Notifications.Contracts;

public class NotificationResponse
{
    public int Id { get; set; }
    public string Type { get; set; } = null!;
    public string Message { get; set; } = null!;
    public int? AssignmentId { get; set; }
    /// <summary>The task's code (digits only) and name; null with no task or a deleted one.</summary>
    public string? AssignmentCode { get; set; }
    public string? AssignmentName { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool IsRead { get; set; }
}
