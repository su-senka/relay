namespace Relay.Core.Features.Notifications.Configuration;

public class EmailNotificationOptions
{
    public const string SectionName = "EmailNotifications";

    /// <summary>Address of the web app, used for links in mails. Falls back to <c>ApplicationAddress</c>.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    public string SenderDisplayName { get; init; } = "Relay";

    /// <summary>Department admins hear about new assignments down to this depth: 1 = top-level only.</summary>
    public int AdminInformedUpToLevel { get; init; } = 1;

    /// <summary>
    /// Inline edits by one person on one task within this many seconds of the last go out as one
    /// e-mail, sent this long after the last edit. 0 sends each at once.
    /// </summary>
    public int EditCoalesceSeconds { get; init; } = 300;
}
