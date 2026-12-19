using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetChildrenOf;

/// <summary>The visible children of several assignments, for "Expand a level".</summary>
public record GetChildrenOfQuery(IReadOnlyCollection<int> Ids, int? DepartmentId) : IRequest<List<ListAssignmentsAssignmentResponse>>;
