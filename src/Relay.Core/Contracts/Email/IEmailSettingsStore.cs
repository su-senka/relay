namespace Relay.Core.Contracts.Email;

/// <summary>Whether the app sends mail, and to whom.</summary>
public enum EmailMode
{
    /// <summary>Nothing is sent.</summary>
    Off,

    /// <summary>Only to the addresses (or @domains) on the allow-list; an empty list sends to nobody.</summary>
    AllowList,

    /// <summary>To every recipient.</summary>
    On
}

public sealed record EmailSettingsSnapshot(EmailMode Mode, IReadOnlyList<string> AllowList);

/// <summary>
/// The super-admin's switch for outgoing mail. Overrides what the configuration says and survives
/// restarts; until the first change the configuration's values are in effect.
/// </summary>
public interface IEmailSettingsStore
{
    EmailSettingsSnapshot Get();

    void SetMode(EmailMode mode);

    void SetAllowList(IReadOnlyList<string> entries);
}
