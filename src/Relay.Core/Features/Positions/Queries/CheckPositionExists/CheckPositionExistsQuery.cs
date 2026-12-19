using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Positions.Queries.CheckPositionExists;

public record CheckPositionExistsQuery(string Abbreviation, int DepartmentId) : IRequest<bool>;
