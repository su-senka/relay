namespace Relay.Core.Features.Tags.Contracts.Queries.GetAllTags;

public record GetAllTagsResponse
{
    public required IReadOnlyList<TagResponse> Tags { get; init; }
}
