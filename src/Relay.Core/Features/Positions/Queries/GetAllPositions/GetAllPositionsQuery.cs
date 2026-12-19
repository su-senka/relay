using Relay.Core.Common.Messaging;
using Relay.Core.Features.Positions.Contracts;

namespace Relay.Core.Features.Positions.Queries.GetAllPositions;

public record GetAllPositionsQuery(int DepartmentId) : IRequest<IReadOnlyList<PositionResponse>>;
