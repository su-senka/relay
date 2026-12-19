namespace Relay.Core.Features.Attachments.Contracts;

public record AttachmentResponse
{
    public required int Id { get; init; }

    public required string SafeFileName { get; init; }

    public required bool IsHidden { get; init; }

    public required string ContentType { get; init; }

    public required DateTime DateInserted { get; init; }

    public required int AssignmentId { get; init; }

    public DateTime? DateModified { get; init; }

    public string Note { get; init; } = string.Empty;

    public required string AuthorGuid { get; init; }

    public string AuthorCommonName { get; init; } = string.Empty;

    public string AssignmentCode { get; init; } = string.Empty;

    /// <summary>How the eye shows it: <c>native</c>, <c>collabora</c>, or null (download only).</summary>
    public string? ViewMode { get; init; }
}
