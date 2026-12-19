namespace Relay.Core.Features.Sections.Contracts.Queries.GetSectionById;

public record GetSectionByIdResponse
{
    public SectionResponse? Section { get; init; }
}
