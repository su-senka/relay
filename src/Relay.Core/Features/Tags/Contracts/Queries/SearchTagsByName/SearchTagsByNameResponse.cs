namespace Relay.Core.Features.Tags.Contracts.Queries.SearchTagsByName;

public record SearchTagsByNameResponse
{
    public required IReadOnlyList<TagResponse> Tags { get; init; }
}
