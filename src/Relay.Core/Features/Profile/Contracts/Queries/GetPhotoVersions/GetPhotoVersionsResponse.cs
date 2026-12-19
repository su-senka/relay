namespace Relay.Core.Features.Profile.Contracts.Queries.GetPhotoVersions;

public record GetPhotoVersionsResponse
{
    public required Dictionary<string, int> Versions { get; init; }
}
