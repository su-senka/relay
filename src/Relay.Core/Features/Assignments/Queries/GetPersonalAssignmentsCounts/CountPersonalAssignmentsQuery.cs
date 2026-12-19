using Relay.Core.Features.Teams;
using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetPersonalAssignmentsCounts;

/// <summary>
/// Personal view's tiles: counts per role and state for the list's request, so a tile says what
/// its list shows. The request's state, role and paging are ignored; the tiles pick those.
/// </summary>
public record CountPersonalAssignmentsQuery(ListPersonalAssingmentsRequest Request) : IRequest<GetPersonalAssignmentsCountsResponse>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.TeamId;
}
