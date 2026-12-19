namespace Relay.Core.Features.Notifications.Contracts;

public class NotificationResponse
{
    public int Id { get; set; }
    public string Type { get; set; } = null!;
    public string Message { get; set; } = null!;
    public int? AssignmentId { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool IsRead { get; set; }
}
