namespace Relay.Core.Features.Attachments.Contracts.Queries.CheckAttachmentExists;

public record CheckAttachmentExistsResponse
{
    public required bool Exists { get; init; }
}
