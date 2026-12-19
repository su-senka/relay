namespace Relay.Core.Features.Sections.Contracts.Queries.GetAllSections;

public record GetAllSectionsResponse
{
    public IReadOnlyList<SectionResponse> Sections { get; init; } = [];
}
