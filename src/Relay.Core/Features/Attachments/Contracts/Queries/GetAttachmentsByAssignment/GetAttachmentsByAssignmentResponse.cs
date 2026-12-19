namespace Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentsByAssignment;

public record GetAttachmentsByAssignmentResponse
{
    public required IReadOnlyList<AttachmentResponse> Attachments { get; init; }
}
