namespace Relay.Core.Features.Positions.Contracts.Queries.GetAllPositions;

public record GetAllPositionsResponse
{
    public required IReadOnlyList<PositionResponse> Functions { get; init; }
}
