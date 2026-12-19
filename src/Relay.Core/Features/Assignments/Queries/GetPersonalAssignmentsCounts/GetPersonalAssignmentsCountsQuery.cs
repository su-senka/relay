using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetPersonalAssignmentsCounts;

/// <summary>Counts per role and state; <paramref name="Year"/> null counts every year (the dashboard).</summary>
public record GetPersonalAssignmentsCountsQuery(Guid PersonGuid, int? Year = null) : IRequest<GetPersonalAssignmentsCountsResponse>;
