using Relay.Core.Domain.Enums;

namespace Relay.Core.Domain.Entities;

public class Notification
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public Person User { get; set; } = null!;
    public NotificationType Type { get; set; }
    public string Message { get; set; } = null!;
    public int? AssignmentId { get; set; }
    public Assignment? Assignment { get; set; }
    public DateTime CreatedAt { get; set; }

    public string? DispatchKey { get; set; }

    public DateTime? ReadAt { get; set; }
}
