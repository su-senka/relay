namespace Relay.Core.Common;

public record PagedResponse<T>
{
    public required IReadOnlyCollection<T> Items { get; init; }

    public required int Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }

    public bool HasMore => Skip + Items.Count < Total;
}
