using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.GetHierarchy;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentHierarchyChildren;

public record GetAssignmentHierarchyChildrenQuery(int Id, string UserGuid) : IRequest<List<GetAssignmentHierarchyResponse>>;
