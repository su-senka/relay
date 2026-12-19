namespace Relay.Core.Features.Profile.Contracts.Queries.GetPhotoVersions;

public record GetPhotoVersionsRequest
{
    public List<Guid> Guids { get; init; } = [];
}
