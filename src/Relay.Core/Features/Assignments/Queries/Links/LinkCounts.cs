using Relay.Core.Contracts.Persistence.Repositories;

namespace Relay.Core.Features.Assignments.Queries.Links;

/// <summary>
/// The link mark on list rows and hierarchy nodes: one query for the
/// whole page, whatever built its rows.
/// </summary>
public static class LinkCounts
{
    public static async Task FillLinkCountsAsync<T>(
        this IAssignmentRepository repository, IReadOnlyCollection<T> rows, Func<T, int> id, Action<T, int> set,
        CancellationToken ct = default)
    {
        if (rows.Count == 0)
            return;

        var counts = await repository.CountLinksAsync(rows.Select(id).ToList(), ct);
        foreach (var row in rows)
            set(row, counts.GetValueOrDefault(id(row)));
    }
}
