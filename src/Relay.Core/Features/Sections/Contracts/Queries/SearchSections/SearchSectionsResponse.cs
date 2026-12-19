namespace Relay.Core.Features.Sections.Contracts.Queries.SearchSections;

public record SearchSectionsResponse
{
    public IReadOnlyList<SectionResponse> Sections { get; init; } = [];
}
