namespace Relay.Web.Auth;

/// <summary>When the BFF refreshes the access token, and what it does when the refresh fails (PERF-02).</summary>
internal static class TokenRefreshPolicy
{
    // The realm's access token lives 300 s. A tolerance of 5 minutes made every request refresh; with 60 s
    // there is one refresh roughly every 4 minutes per session.
    public static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(60);

    public static bool IsDue(DateTimeOffset now, DateTimeOffset expiresAt) => now + Tolerance >= expiresAt;

    /// <summary>A failed refresh (outage, 5xx) keeps the session while the current token is still valid.</summary>
    public static bool KeepOnFailure(DateTimeOffset now, DateTimeOffset expiresAt) => now < expiresAt;
}
