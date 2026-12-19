using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.GetHierarchy;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentHierarchy;

public record GetAssignmentHierarchyQuery(int Id, string UserGuid) : IRequest<GetAssignmentHierarchyResponse>;
