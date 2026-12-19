using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Extensions;
using Relay.Core.Features.Comments.Queries.GetComments;
using Relay.Core.Features.Comments.Commands.AddComment;
using Relay.Core.Features.Comments.Commands.RemoveComment;
using Relay.Core.Features.Comments.Contracts.Queries.GetComments;
using Relay.Core.Features.Comments.Contracts.Commands.AddComment;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/comments")]
[Authorize]
public class CommentsV1Controller(IMediator mediator) : ControllerBase
{
    private readonly IMediator _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(GetCommentsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetCommentsResponse>> GetComments(
        [FromQuery] int assignmentId,
        CancellationToken cancellationToken)
    {
        var query = new GetCommentsQuery(assignmentId);
        var comments = await _mediator.Send(query, cancellationToken);

        var response = new GetCommentsResponse { Comments = comments };
        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(typeof(AddCommentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AddCommentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AddCommentResponse>> AddComment(
        [FromBody] AddCommentRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.GetGuid(), out var callerGuid))
            return Unauthorized();

        Request.Headers.TryGetValue("X-Idempotency-Key", out var idempotencyHeader);

        var command = new AddCommentCommand(
            request.AssignmentId,
            request.Text,
            callerGuid.ToString(),
            idempotencyHeader.FirstOrDefault());

        var response = await _mediator.Send(command, cancellationToken);

        if (!response.Created)
            return Ok(response);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> RemoveComment(
        [FromRoute] int id,
        [FromQuery] string? authorGuid,
        CancellationToken cancellationToken)
    {
        _ = authorGuid;

        if (!Guid.TryParse(User.GetGuid(), out var callerGuid))
            return Unauthorized();

        var command = new RemoveCommentCommand(id, callerGuid.ToString());
        await _mediator.Send(command, cancellationToken);

        return Ok();
    }
}
