namespace Relay.Core.Features.Sections.Contracts.Queries.SearchSections;

public record SearchSectionsRequest
{
    public string SearchString { get; init; } = string.Empty;

    public int DepartmentId { get; init; }

    public int MaxResults { get; init; } = 5;
}
