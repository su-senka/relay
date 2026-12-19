using Relay.Core.Features.Teams;
using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.CountAssignmentsByState;

/// <summary>The counts behind the list's state segments; takes the list request, ignores states and paging.</summary>
public record CountAssignmentsByStateQuery(ListAssignmentsRequest Request) : IRequest<AssignmentStateCounts>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.TeamId;
}
