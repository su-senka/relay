using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Refs;

namespace Relay.Api.Controllers;

/// <summary>References in rich text.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/refs")]
[Authorize]
public class RefsV1Controller(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// What the chips of one text show: every requested id once, a stub for one the caller may not open
    /// (or that was deleted). A POST because a text may carry up to 100 ids.
    /// </summary>
    [HttpPost("resolve")]
    [ProducesResponseType(typeof(ResolveRefsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ResolveRefsResponse>> Resolve([FromBody] ResolveRefsRequest request, CancellationToken cancellationToken)
        => await mediator.Send(new ResolveRefsQuery(request.AssignmentIds ?? []), cancellationToken);
}
