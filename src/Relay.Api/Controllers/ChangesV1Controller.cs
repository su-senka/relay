using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;
using Relay.Core.Features.Auditing.Contracts.Queries.GetAssignmentHistory;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/changes")]
[Authorize]
public class ChangesV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GetAssignmentHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAssignmentHistoryResponse>> GetHistory(
        [FromQuery] int assignmentId,
        [FromQuery] int maxDaysOld = 365,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        var query = new GetAssignmentHistoryQuery(assignmentId, maxDaysOld, take);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }
}
