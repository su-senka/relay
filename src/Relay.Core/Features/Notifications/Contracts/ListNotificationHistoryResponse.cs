namespace Relay.Core.Features.Notifications.Contracts;

public class ListNotificationHistoryResponse
{
    public List<NotificationResponse> Items { get; set; } = [];
    public bool HasMore { get; set; }
}
