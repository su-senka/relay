using Relay.Core.Common.Messaging;
using Relay.Core.Features.Positions.Contracts;

namespace Relay.Core.Features.Positions.Queries.GetPositionById;

public record GetPositionByIdQuery(int FunctionId) : IRequest<PositionResponse>;
