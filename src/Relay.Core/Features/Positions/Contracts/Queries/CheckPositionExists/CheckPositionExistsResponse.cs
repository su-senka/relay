namespace Relay.Core.Features.Positions.Contracts.Queries.CheckPositionExists;

public record CheckPositionExistsResponse
{
    public required bool Exists { get; init; }
}
