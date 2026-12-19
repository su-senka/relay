using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;
using Relay.Core.Features.Auditing.Contracts.Queries.GetAssignmentHistory;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/changes")]
[Authorize]
public class ChangesV1Controller(
    IMediator mediator,
    IAssignmentAuthorizationService assignmentAuthorizationService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GetAssignmentHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAssignmentHistoryResponse>> GetHistory(
        [FromQuery] int assignmentId,
        [FromQuery] int maxDaysOld = 365,
        [FromQuery] int take = 50,
        [FromQuery] bool all = false,
        CancellationToken cancellationToken = default)
    {
        // Attachment entries name the files, so they follow the attachment read rule: someone who
        // may see the assignment but not its documents gets the history without them.
        var includeAttachments = await assignmentAuthorizationService.CanReadAttachmentsAsync(assignmentId, User);
        var query = new GetAssignmentHistoryQuery(assignmentId, maxDaysOld, take, includeAttachments, all);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }
}
