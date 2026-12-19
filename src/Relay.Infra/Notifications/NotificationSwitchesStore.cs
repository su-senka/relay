using System.Text.Json;
using Microsoft.Extensions.Logging;
using Relay.Core.Contracts.Notifications;

namespace Relay.Infra.Notifications;

/// <summary>The switches in a JSON file next to the attachments (like <c>EmailSettingsStore</c>); all on when it is missing.</summary>
public sealed class NotificationSwitchesStore : INotificationSwitchesStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly object _gate = new();
    private readonly string _path;
    private readonly ILogger<NotificationSwitchesStore> _logger;
    private Stored _current;

    public NotificationSwitchesStore(string path, ILogger<NotificationSwitchesStore> logger)
    {
        _path = path;
        _logger = logger;
        _current = Load() ?? new Stored(MentionNotices: true);
    }

    public bool MentionNotices
    {
        get { lock (_gate) return _current.MentionNotices; }
    }

    public void SetMentionNotices(bool on)
    {
        lock (_gate)
        {
            _current = _current with { MentionNotices = on };
            Save();
        }
    }

    private Stored? Load()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<Stored>(File.ReadAllText(_path), Json) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not read {Path}; all notification switches on", _path);
            return null;
        }
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_current, Json));
        File.Move(temp, _path, overwrite: true);
    }

    private sealed record Stored(bool MentionNotices);
}
