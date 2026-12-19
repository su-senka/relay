using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.AnySubordinates;

public record AnySubordinatesQuery(int Id) : IRequest<bool>;
