using Relay.Core.Domain.Enums;

namespace Relay.Core.Domain.Entities;

public class TaskUserNotification
{
    public Guid UserId { get; set; }
    public Person User { get; set; } = null!;
    public int TaskId { get; set; }
    public Assignment Task { get; set; } = null!;
    public NotificationSettingFlags Settings { get; set; }
}
