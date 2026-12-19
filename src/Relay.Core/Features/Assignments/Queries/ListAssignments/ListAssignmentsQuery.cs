using Relay.Core.Features.Teams;
using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Queries.ListAssignments;

public record ListAssignmentsQuery(ListAssignmentsRequest Request) : IRequest<ListAssignmentsResponse>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.TeamId;
}
