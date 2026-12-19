using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.GetSharedAssignmentIds;

public record GetSharedAssignmentIdsQuery(int DepartmentId) : IRequest<int[]>;
