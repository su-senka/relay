namespace Relay.Core.Features.Tags.Contracts;

public record TagResponse
{
    public required int Id { get; init; }

    public required string Name { get; init; }
}
