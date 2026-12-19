namespace Relay.Core.Features.Attachments.Contracts.Queries.AuditAttachmentStorage;

public record AttachmentStorageAuditResponse
{
    public const int MaxListedPaths = 100;

    public required bool Supported { get; init; }

    public required int DatabaseRowCount { get; init; }

    public required int StorageFileCount { get; init; }

    public required int MissingFileCount { get; init; }

    public required int OrphanFileCount { get; init; }

    public required IReadOnlyList<string> MissingFiles { get; init; }

    public required IReadOnlyList<string> OrphanFiles { get; init; }

    public bool HasDrift => MissingFileCount > 0 || OrphanFileCount > 0;
}
