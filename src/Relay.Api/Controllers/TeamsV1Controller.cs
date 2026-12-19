using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Teams;

namespace Relay.Api.Controllers;

/// <summary>"Teams": kept by a department's admins, seen by its people.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/teams")]
[Authorize]
public class TeamsV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(List<TeamSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TeamSummaryResponse>>> List([FromQuery] int departmentId, CancellationToken cancellationToken)
        => await mediator.Send(new ListDepartmentTeamsQuery(departmentId), cancellationToken);

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TeamResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TeamResponse>> Get(int id, [FromQuery] int year, CancellationToken cancellationToken)
        => await mediator.Send(new GetTeamQuery(id, year), cancellationToken);

    [HttpGet("of-person/{personGuid:guid}")]
    [ProducesResponseType(typeof(List<TeamSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TeamSummaryResponse>>> OfPerson(Guid personGuid, CancellationToken cancellationToken)
        => await mediator.Send(new ListTeamsQuery(personGuid), cancellationToken);

    [HttpPost]
    [ProducesResponseType(typeof(CreatedTeamResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CreatedTeamResponse>> Create([FromBody] CreateTeamRequest request, CancellationToken cancellationToken)
        => new CreatedTeamResponse(await mediator.Send(
            new CreateTeamCommand(request.DepartmentId, request.Name ?? string.Empty, request.Description, request.MemberGuids), cancellationToken));

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTeamRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateTeamCommand(id, request.Name ?? string.Empty, request.Description, request.MemberGuids), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteTeamCommand(id), cancellationToken);
        return NoContent();
    }
}
