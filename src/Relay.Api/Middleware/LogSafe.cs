namespace Relay.Api.Middleware;

/// <summary>
/// A value the client chose, made safe for a log line: without CR and LF it can't start a fake entry in a
/// text sink such as the console.
/// </summary>
public static class LogSafe
{
    public static string Line(string? value) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Replace("\r", string.Empty).Replace("\n", string.Empty);
}
