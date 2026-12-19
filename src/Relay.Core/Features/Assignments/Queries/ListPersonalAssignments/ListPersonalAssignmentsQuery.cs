using Relay.Core.Features.Teams;
using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;

public record ListPersonalAssignmentsQuery(ListPersonalAssingmentsRequest Request) : IRequest<ListPersonalAssignmentsResponse>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.TeamId;
}
