namespace Relay.Core.Contracts.Wopi;

public record WopiTokenPayload
{
    public required int AttachmentId { get; init; }
    public required Guid UserGuid { get; init; }
    public required string UserName { get; init; }
    public required bool CanWrite { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}

public interface IWopiTokenService
{
    string IssueToken(WopiTokenPayload payload);

    WopiTokenPayload? ValidateToken(string token);
}
