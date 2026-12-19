namespace Relay.Core.Features.Positions.Contracts.Queries.GetPositionById;

public record GetPositionByIdRequest
{
    public required int FunctionId { get; init; }
}
