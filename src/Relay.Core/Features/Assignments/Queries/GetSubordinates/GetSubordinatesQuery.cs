using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetSubordinates;

public record GetSubordinatesQuery(int Id) : IRequest<List<ListAssignmentsAssignmentResponse>>;
