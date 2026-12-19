namespace Relay.Core.Contracts.Wopi;

public record WopiTokenPayload
{
    public required int AttachmentId { get; init; }
    public required Guid UserGuid { get; init; }
    public required string UserName { get; init; }
    public required bool CanWrite { get; init; }

    /// <summary>
    /// The caller's app-admin role when the session was issued. The WOPI host has no signed-in
    /// user, so this is the one right it cannot look up again; everything else is re-checked.
    /// </summary>
    public bool IsSuperAdmin { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}

public interface IWopiTokenService
{
    string IssueToken(WopiTokenPayload payload);

    WopiTokenPayload? ValidateToken(string token);
}
