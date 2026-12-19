using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.MyWork;

namespace Relay.Api.Controllers;

/// <summary>My work, the caller's own page.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/my-work")]
[Authorize]
public class MyWorkV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(MyWorkResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MyWorkResponse>> Get([FromQuery] int year, CancellationToken cancellationToken)
        => await mediator.Send(new GetMyWorkQuery(year), cancellationToken);
}
