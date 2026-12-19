using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.CountSubordinates;

public record CountSubordinatesQuery(int Id) : IRequest<int>;
