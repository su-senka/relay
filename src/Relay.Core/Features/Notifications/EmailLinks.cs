namespace Relay.Core.Features.Notifications;

public static class EmailLinks
{
    /// <summary>
    /// The address of an assignment in the web app. <paramref name="baseUrl"/> is the app's address
    /// ("https://relay.example.com"); a bare host is read as https. Empty when no address is configured, so a
    /// mail never carries a link that points at the wrong place.
    /// </summary>
    public static string AssignmentUrl(string? baseUrl, int assignmentId)
    {
        var root = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (root.Length == 0)
            return string.Empty;

        if (!root.Contains("://", StringComparison.Ordinal))
            root = $"https://{root}";

        return $"{root}/assignments/{assignmentId}";
    }
}
