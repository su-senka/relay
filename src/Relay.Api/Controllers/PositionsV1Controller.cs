using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Positions.Queries.GetAllPositions;
using Relay.Core.Features.Positions.Queries.GetPositionById;
using Relay.Core.Features.Positions.Queries.CheckPositionExists;
using Relay.Core.Features.Positions.Commands.AddPosition;
using Relay.Core.Features.Positions.Commands.DeletePosition;
using Relay.Core.Features.Positions.Commands.UpdatePosition;
using Relay.Core.Features.Positions.Queries.CheckPositionHasAssignments;
using Relay.Core.Features.Positions.Contracts.Queries.GetAllPositions;
using Relay.Core.Features.Positions.Contracts.Queries.GetPositionById;
using Relay.Core.Features.Positions.Contracts.Queries.CheckPositionExists;
using Relay.Core.Features.Positions.Contracts.Commands.AddPosition;
using Relay.Core.Features.Positions.Contracts.Commands.UpdatePosition;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/positions")]
[Authorize]
public class PositionsV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GetAllPositionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAllPositionsResponse>> GetAll(
        [FromQuery] int departmentId,
        CancellationToken cancellationToken)
    {
        var query = new GetAllPositionsQuery(departmentId);
        var functions = await mediator.Send(query, cancellationToken);

        var response = new GetAllPositionsResponse { Functions = functions };
        return Ok(response);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(GetPositionByIdResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetPositionByIdResponse>> GetById(
        [FromRoute] int id,
        CancellationToken cancellationToken)
    {
        var query = new GetPositionByIdQuery(id);
        var function = await mediator.Send(query, cancellationToken);

        var response = new GetPositionByIdResponse { Function = function };
        return Ok(response);
    }

    [HttpGet("exists")]
    [ProducesResponseType(typeof(CheckPositionExistsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckPositionExistsResponse>> Exists(
        [FromQuery] string abbreviation,
        [FromQuery] int departmentId,
        CancellationToken cancellationToken)
    {
        var query = new CheckPositionExistsQuery(abbreviation, departmentId);
        var exists = await mediator.Send(query, cancellationToken);

        var response = new CheckPositionExistsResponse { Exists = exists };
        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> Add(
        [FromBody] AddPositionRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AddPositionCommand(
            request.Abbreviation,
            request.PositionName,
            request.ManagerGuid,
            request.DepartmentId);
        await mediator.Send(command, cancellationToken);

        return Created();
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> Update(
        [FromRoute] int id,
        [FromBody] UpdatePositionRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdatePositionCommand(
            id,
            request.Abbreviation,
            request.PositionName,
            request.ManagerGuid);
        await mediator.Send(command, cancellationToken);

        return Ok();
    }

    [HttpGet("{id:int}/has-assignments")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> HasAssignments([FromRoute] int id, CancellationToken cancellationToken)
        => Ok(new { hasAssignments = await mediator.Send(new CheckPositionHasAssignmentsQuery(id), cancellationToken) });

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete([FromRoute] int id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeletePositionCommand(id), cancellationToken);
        return NoContent();
    }
}
