namespace Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentEditSession;

public record GetAttachmentEditSessionResponse
{
    public required string ActionUrl { get; init; }

    public required string AccessToken { get; init; }

    public required long AccessTokenTtl { get; init; }

    public required string FileName { get; init; }
}
