using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.Auditing.Contracts.Queries.GetAssignmentHistory;

public record GetAssignmentHistoryResponse
{
    public required IReadOnlyList<HistoryEntryResponse> Entries { get; init; }

    public required bool HasMore { get; init; }
}

public record HistoryEntryResponse
{
    public required Guid CorrelationId { get; init; }

    public required DateTime OccurredAtUtc { get; init; }

    public required PersonResponse Actor { get; init; }

    public required bool IsSystemGenerated { get; init; }

    public string? Note { get; init; }

    public required IReadOnlyList<HistoryItemResponse> Items { get; init; }
}

public record HistoryItemResponse
{
    public required string Kind { get; init; }

    public required bool IsSystemGenerated { get; init; }

    public required IReadOnlyList<HistoryFieldChangeResponse> Fields { get; init; }
}

public record HistoryFieldChangeResponse
{
    public required string Field { get; init; }

    public string? From { get; init; }
    public string? To { get; init; }

    public string? FromLabel { get; init; }

    public string? ToLabel { get; init; }
}
