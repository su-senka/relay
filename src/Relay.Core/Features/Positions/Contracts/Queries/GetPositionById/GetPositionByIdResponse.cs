namespace Relay.Core.Features.Positions.Contracts.Queries.GetPositionById;

public record GetPositionByIdResponse
{
    public required PositionResponse Function { get; init; }
}
