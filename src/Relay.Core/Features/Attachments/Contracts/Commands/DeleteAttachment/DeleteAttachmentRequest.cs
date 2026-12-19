namespace Relay.Core.Features.Attachments.Contracts.Commands.DeleteAttachment;

public record DeleteAttachmentRequest
{
    public required int Id { get; init; }

    public required string UserGuid { get; init; }
}
