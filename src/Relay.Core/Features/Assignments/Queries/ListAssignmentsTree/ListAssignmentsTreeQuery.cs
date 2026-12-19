using Relay.Core.Features.Teams;
using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignmentsTree;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.ListAssignmentsTree;

/// <summary>The task list with "Flat list" off and a filter set: the matches as a tree.</summary>
public record ListAssignmentsTreeQuery(ListAssignmentsRequest Request) : IRequest<ListAssignmentsTreeResponse>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.TeamId;
}

/// <summary>Personal view with "Flat list" off and a filter set: the matches as a tree.</summary>
public record ListPersonalAssignmentsTreeQuery(ListPersonalAssingmentsRequest Request) : IRequest<ListAssignmentsTreeResponse>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.TeamId;
}
