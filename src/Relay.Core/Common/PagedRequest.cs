namespace Relay.Core.Common;

public record PagedRequest
{
    public int Skip { get; init; } = 0;

    public int Take { get; init; } = 20;

    public string? SortBy { get; init; }

    public SortDirection SortDirection { get; init; } = SortDirection.Ascending;
}

public enum SortDirection
{
    Ascending,
    Descending
}
