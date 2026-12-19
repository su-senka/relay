using Relay.Core.Features.Teams;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;

namespace Relay.Core.Features.Assignments.Queries.ExportAssignments;

public record ExportAssignmentsQuery(ExportAssignmentsRequest Request) : IRequest<FileStreamResult>, ITeamFiltered
{
    int? ITeamFiltered.FilterTeamId => Request.Filters.TeamId;
}
