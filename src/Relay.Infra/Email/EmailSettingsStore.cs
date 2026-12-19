using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Email;
using Relay.Infra.Email.Configuration;

namespace Relay.Infra.Email;

/// <summary>Keeps the super-admin's choice in a JSON file next to the attachments, so it survives restarts.</summary>
public sealed class EmailSettingsStore : IEmailSettingsStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly object _gate = new();
    private readonly string _path;
    private readonly ILogger<EmailSettingsStore> _logger;
    private EmailSettingsSnapshot _current;

    public EmailSettingsStore(string path, IOptions<SmtpSettings> configured, ILogger<EmailSettingsStore> logger)
    {
        _path = path;
        _logger = logger;
        _current = Load() ?? FromConfiguration(configured.Value);
    }

    public EmailSettingsSnapshot Get()
    {
        lock (_gate) return _current;
    }

    public void SetMode(EmailMode mode)
    {
        lock (_gate)
        {
            _current = _current with { Mode = mode };
            Save();
        }
    }

    public void SetAllowList(IReadOnlyList<string> entries)
    {
        lock (_gate)
        {
            _current = _current with { AllowList = entries.ToList() };
            Save();
        }
    }

    /// <summary>The configuration with the stored choice laid over its mode and allow-list.</summary>
    public SmtpSettings Apply(SmtpSettings configured)
    {
        var current = Get();
        return configured.WithMode(current.Mode, current.AllowList);
    }

    private static EmailSettingsSnapshot FromConfiguration(SmtpSettings settings) => new(
        !settings.Enabled ? EmailMode.Off
            : settings.RecipientFilter == RecipientFilterMode.Off ? EmailMode.On
            : EmailMode.AllowList,
        settings.RecipientAllowList.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim()).ToList());

    private EmailSettingsSnapshot? Load()
    {
        try
        {
            if (!File.Exists(_path))
                return null;

            var stored = JsonSerializer.Deserialize<Stored>(File.ReadAllText(_path), Json);
            return stored is null ? null : new EmailSettingsSnapshot(stored.Mode, stored.AllowList ?? []);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not read {Path}; falling back to the configured email settings", _path);
            return null;
        }
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new Stored(_current.Mode, _current.AllowList.ToList()), Json));
        File.Move(temp, _path, overwrite: true);
    }

    private sealed record Stored(EmailMode Mode, List<string>? AllowList);
}
