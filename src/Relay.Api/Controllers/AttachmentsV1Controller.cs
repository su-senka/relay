using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Attachments.Commands.AddAttachment;
using Relay.Core.Features.Attachments.Commands.DeleteAttachment;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Attachments.Queries.CheckAttachmentExists;
using Relay.Core.Features.Attachments.Queries.GetAttachmentsByAssignment;
using Relay.Core.Features.Attachments.Queries.AuditAttachmentStorage;
using Relay.Core.Features.Attachments.Queries.GetAttachmentEditSession;
using Relay.Core.Features.Attachments;
using Relay.Core.Features.Attachments.Contracts.Commands.AddAttachment;
using Relay.Core.Features.Attachments.Contracts.Queries.AuditAttachmentStorage;
using Relay.Core.Features.Attachments.Contracts.Queries.CheckAttachmentExists;
using Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentEditSession;
using Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentsByAssignment;

using System.Text.Json;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Attachments.Exceptions;
using Relay.Core.Features.Attachments.Queries.GetAttachmentDownload;
using Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/attachments")]
[Authorize]
public class AttachmentsV1Controller(
    IMediator mediator,
    IUnitOfWork unitOfWork,
    IAssignmentAuthorizationService assignmentAuthorizationService)
    : ControllerBase
{
    [HttpGet("paged")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetPagedAttachments([FromBody] AttachmentGridFiltersBo filters)
    {
        var query = new GetPagedAttachmentsQuery(filters);
        var data = await mediator.Send(query);

        return Ok(data);
    }

    [HttpGet]
    [ProducesResponseType(typeof(GetAttachmentsByAssignmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAttachmentsByAssignmentResponse>> GetAttachmentsByAssignment(
        [FromQuery] int assignmentId,
        CancellationToken cancellationToken)
    {
        if (!await assignmentAuthorizationService.CanReadAttachmentsAsync(assignmentId, User))
            return Forbid();

        var query = new GetAttachmentsByAssignmentQuery(assignmentId);
        var attachments = await mediator.Send(query, cancellationToken);

        var response = new GetAttachmentsByAssignmentResponse
        {
            Attachments = attachments
        };

        return Ok(response);
    }

    [HttpGet("exists")]
    [ProducesResponseType(typeof(CheckAttachmentExistsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckAttachmentExistsResponse>> CheckAttachmentExists(
        [FromQuery] int assignmentId,
        [FromQuery] string name,
        CancellationToken cancellationToken)
    {
        if (!await assignmentAuthorizationService.CanReadAttachmentsAsync(assignmentId, User))
            return Forbid();

        var query = new CheckAttachmentExistsQuery(assignmentId, name);
        var exists = await mediator.Send(query, cancellationToken);

        var response = new CheckAttachmentExistsResponse { Exists = exists };

        return Ok(response);
    }

    [HttpGet("{id:int}/edit-session")]
    [ProducesResponseType(typeof(GetAttachmentEditSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<GetAttachmentEditSessionResponse>> GetAttachmentEditSession(
        int id,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.GetGuid(), out var callerGuid))
            return Unauthorized();

        int assignmentId;
        try
        {
            var attachment = await unitOfWork.AttachmentsRepository.GetByIdAsync(id);
            assignmentId = attachment.AssignmentId;
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return NotFound();
        }

        if (!await assignmentAuthorizationService.CanReadAttachmentsAsync(assignmentId, User))
            return Forbid();

        var canWrite = await assignmentAuthorizationService.CanWriteAttachmentsAsync(assignmentId, User);
        var userName = User.Identity?.Name ?? User.FindFirst("name")?.Value ?? "User";

        try
        {
            var query = new GetAttachmentEditSessionQuery(id, callerGuid, userName, canWrite);
            var response = await mediator.Send(query, cancellationToken);

            return Ok(response);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return NotFound();
        }
        catch (UnsupportedAttachmentInlineEditException ex)
        {
            return UnprocessableEntity(new ProblemDetails
            {
                Title = "Unsupported attachment type",
                Detail = ex.Message,
                Status = StatusCodes.Status422UnprocessableEntity
            });
        }
        catch (InlineEditorUnavailableException ex)
        {
            return Problem(
                detail: ex.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Online editor unavailable");
        }
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(AddAttachmentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AddAttachmentResponse>> UploadAttachment(
        IFormFile file,
        [FromForm] string metadata,
        CancellationToken cancellationToken)
    {
        if (file.Length == 0)
            return BadRequest("File must be provided.");

        if (file.Length > AttachmentUploadOptions.AttachmentMaxSizeBytes)
        {
            var maxSizeMb = AttachmentUploadOptions.ToDisplayMegabytes(AttachmentUploadOptions.AttachmentMaxSizeBytes);
            return BadRequest($"The attachment exceeds the maximum allowed size of {maxSizeMb} MB.");
        }

        AddAttachmentRequest request;
        try
        {
            request = JsonSerializer.Deserialize<AddAttachmentRequest>(metadata)
                ?? throw new JsonException("Metadata deserialized to null.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return BadRequest($"Invalid metadata JSON: {ex.Message}");
        }

        if (!Guid.TryParse(User.GetGuid(), out var callerGuid))
            return Unauthorized();

        request.AuthorGuid = callerGuid.ToString();

        if (!await assignmentAuthorizationService.CanWriteAttachmentsAsync(request.AssignmentId, User))
            return Problem(
                detail: "You are not authorized to add attachments to this assignment. Only the owner, responsible person, cooperators, and department admins may upload attachments.",
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden");

        try
        {
            var command = new AddAttachmentCommand(file, request);
            var response = await mediator.Send(command, cancellationToken);

            return CreatedAtAction(nameof(UploadAttachment), response);
        }
        catch (DuplicateAttachmentException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ArgumentException ex) when (ex.ParamName == "fileName")
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("{id:int}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DownloadAttachment(int id, CancellationToken cancellationToken)
    {
        int assignmentId;
        try
        {
            var attachmentEntity = await unitOfWork.AttachmentsRepository.GetByIdAsync(id);
            assignmentId = attachmentEntity.AssignmentId;
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return NotFound();
        }

        if (!await assignmentAuthorizationService.CanReadAttachmentsAsync(assignmentId, User))
            return Forbid();

        var query = new GetAttachmentDownloadQuery(id);
        var attachment = await mediator.Send(query, cancellationToken);

        return File(attachment.FileBytes, attachment.ContentType, attachment.DownloadName);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteAttachment(
        int id,
        [FromQuery] string? userGuid,
        CancellationToken cancellationToken)
    {
        _ = userGuid;

        if (!Guid.TryParse(User.GetGuid(), out var callerGuid))
            return Unauthorized();

        int assignmentId;
        try
        {
            var attachment = await unitOfWork.AttachmentsRepository.GetByIdAsync(id);
            assignmentId = attachment.AssignmentId;
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return NotFound();
        }

        if (!await assignmentAuthorizationService.CanWriteAttachmentsAsync(assignmentId, User))
            return Problem(
                detail: "You are not authorized to remove attachments from this assignment. Only the owner, responsible person, cooperators, and department admins may delete attachments.",
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden");

        var command = new DeleteAttachmentCommand(id, callerGuid.ToString());
        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    [HttpGet("storage-audit")]
    [ProducesResponseType(typeof(AttachmentStorageAuditResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AttachmentStorageAuditResponse>> AuditStorage(CancellationToken cancellationToken)
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        var result = await mediator.Send(new AuditAttachmentStorageQuery(), cancellationToken);

        return Ok(result);
    }

    [HttpPost("{id:int}/restore")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult RestoreAttachment(int id)
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        return StatusCode(StatusCodes.Status410Gone, "Restore is disabled in this release.");
    }
}
