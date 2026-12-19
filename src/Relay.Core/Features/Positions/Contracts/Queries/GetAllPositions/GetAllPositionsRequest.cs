namespace Relay.Core.Features.Positions.Contracts.Queries.GetAllPositions;

public record GetAllPositionsRequest
{
    public required int DepartmentId { get; init; }
}
