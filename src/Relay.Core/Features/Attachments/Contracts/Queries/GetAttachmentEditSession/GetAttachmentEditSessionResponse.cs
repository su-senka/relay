namespace Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentEditSession;

public record GetAttachmentEditSessionResponse
{
    /// <summary><c>collabora</c> (open <see cref="ActionUrl"/> with the token) or, for a read-only
    /// session on a PDF / image / text file, <c>native</c> (the browser shows the file itself; no
    /// token is issued).</summary>
    public string Kind { get; init; } = AttachmentViewPolicy.Collabora;

    public string? ActionUrl { get; init; }

    public string? AccessToken { get; init; }

    public long? AccessTokenTtl { get; init; }

    public required string FileName { get; init; }
}
