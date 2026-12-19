namespace Relay.Core.Contracts.Notifications;

/// <summary>
/// App-wide notification switches a super-admin sets in Admin. Kept next to
/// the attachments like the e-mail mode, so they survive restarts without a migration.
/// </summary>
public interface INotificationSwitchesStore
{
    /// <summary>The "Mention" notice. Off: nobody gets one, and the Profile switch is hidden.</summary>
    bool MentionNotices { get; }

    void SetMentionNotices(bool on);
}
