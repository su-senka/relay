using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Reservations.Commands.CreateReservedNumber;
using Relay.Core.Features.Reservations.Commands.RemoveReservedNumber;
using Relay.Core.Features.Reservations.Commands.UpdateReservedNumber;
using Relay.Core.Features.Reservations.Queries.GetCommonUnusedReservedNumbers;
using Relay.Core.Features.Reservations.Queries.GetReservedNumbers;
using Relay.Core.Features.Reservations.Contracts.Commands.CreateReservedNumber;
using Relay.Core.Features.Reservations.Contracts.Queries.GetCommonUnusedReservedNumbers;
using Relay.Core.Features.Reservations.Contracts.Queries.GetReservedNumbers;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/reservations")]
[Authorize]
public class ReservationsV1Controller(IMediator mediator)
    : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GetReservedNumbersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetReservedNumbersResponse>> GetReservedNumbers(
        [FromQuery] int departmentId,
        [FromQuery] int year,
        CancellationToken cancellationToken)
    {
        var query = new GetReservedNumbersQuery(departmentId, year);
        var reservations = await mediator.Send(query, cancellationToken);

        var response = new GetReservedNumbersResponse
        {
            Reservations = reservations
        };

        return Ok(response);
    }

    [HttpPost("common-unused")]
    [ProducesResponseType(typeof(GetCommonUnusedReservedNumbersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetCommonUnusedReservedNumbersResponse>> GetCommonUnusedReservedNumbers(
        [FromBody] GetCommonUnusedReservedNumbersRequest request,
        CancellationToken cancellationToken)
    {
        var query = new GetCommonUnusedReservedNumbersQuery(request.Year, request.DepartmentIds);
        var reservations = await mediator.Send(query, cancellationToken);

        var response = new GetCommonUnusedReservedNumbersResponse
        {
            Reservations = reservations
        };

        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CreateReservedNumberResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CreateReservedNumberResponse>> CreateReservedNumber(
        [FromBody] CreateReservedNumberRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateReservedNumberCommand(
            request.Number,
            request.DepartmentId,
            request.AssignmentId,
            request.OwnerId,
            request.Note,
            request.Year
        );

        var response = await mediator.Send(command, cancellationToken);

        return CreatedAtAction(nameof(CreateReservedNumber), response);
    }

    [HttpPut("{guid:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateReservedNumber(Guid guid, [FromBody] UpdateReservedNumberRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateReservedNumberCommand(guid, request.OwnerGuid, request.Note), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{guid:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RemoveReservedNumber(Guid guid, CancellationToken cancellationToken)
    {
        var command = new RemoveReservedNumberCommand(guid);
        await mediator.Send(command, cancellationToken);

        return NoContent();
    }
}
