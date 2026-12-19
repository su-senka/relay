using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPinnedAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetPinnedAssignments;

public record GetPinnedAssignmentsQuery(string UserId) : IRequest<List<PinnedAssignmentResponse>>;
