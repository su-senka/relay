using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.AnyUnclosedSubordinates;

public record AnyUnclosedSubordinatesQuery(int Id) : IRequest<bool>;
