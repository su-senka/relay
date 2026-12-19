using Relay.Core.Contracts.Email;

namespace Relay.Infra.Email.Configuration;

/// <summary>Who the app may send mail to.</summary>
public enum RecipientFilterMode
{
    /// <summary>Only addresses (or @domains) in <see cref="SmtpSettings.RecipientAllowList"/>; an empty list sends to nobody.</summary>
    AllowList,

    /// <summary>No restriction.</summary>
    Off
}

public class SmtpSettings
{
    public const string SectionName = "SmtpSettings";
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; }
    public List<string> TrustedAuthorities { get; init; } = [];
    public string FromAddress { get; init; } = string.Empty;

    /// <summary>The display name of the sender. Blank falls back to <see cref="DefaultFromName"/>.</summary>
    public string FromName
    {
        get => string.IsNullOrWhiteSpace(_fromName) ? DefaultFromName : _fromName;
        init => _fromName = value;
    }

    public const string DefaultFromName = "Relay";
    private readonly string _fromName = string.Empty;

    public bool Enabled { get; init; }

    /// <summary>Defaults to <see cref="RecipientFilterMode.AllowList"/>: leaving the key out fails closed, never open.</summary>
    public RecipientFilterMode RecipientFilter { get; init; } = RecipientFilterMode.AllowList;

    /// <summary>Full addresses ("jan.novak@example.com") or whole domains ("@example.com"), compared case-insensitively.</summary>
    public List<string> RecipientAllowList { get; init; } = [];

    /// <summary>This configuration with the mode and allow-list a super-admin chose at runtime.</summary>
    public SmtpSettings WithMode(EmailMode mode, IEnumerable<string> allowList) => new()
    {
        Host = Host,
        Port = Port,
        TrustedAuthorities = TrustedAuthorities,
        FromAddress = FromAddress,
        FromName = FromName,
        Enabled = mode != EmailMode.Off,
        RecipientFilter = mode == EmailMode.On ? RecipientFilterMode.Off : RecipientFilterMode.AllowList,
        RecipientAllowList = allowList.ToList()
    };

    /// <summary>The recipients this configuration lets through, in their original order.</summary>
    public List<string> FilterRecipients(IEnumerable<string> recipients)
    {
        if (RecipientFilter == RecipientFilterMode.Off)
            return recipients.ToList();

        var entries = RecipientAllowList
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .ToList();

        return recipients.Where(r => IsAllowed(r, entries)).ToList();
    }

    private static bool IsAllowed(string recipient, List<string> entries)
    {
        var address = recipient.Trim();
        return entries.Any(e => e.StartsWith('@')
            ? address.EndsWith(e, StringComparison.OrdinalIgnoreCase)
            : string.Equals(address, e, StringComparison.OrdinalIgnoreCase));
    }
}
