namespace Relay.Core.Features.Notifications.Configuration;

public class EmailNotificationOptions
{
    public const string SectionName = "EmailNotifications";

    public string BaseUrl { get; init; } = string.Empty;

    public string SenderDisplayName { get; init; } = "Relay";

    public int AdminInformedUpToLevel { get; init; } = 1;
}
