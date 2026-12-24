using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Relay.Core.Features.Attachments.Commands.AddAttachment;
using Relay.Core.Features.Attachments.Commands.DeleteAttachment;
using Relay.Core.Features.Attachments.Commands.RestoreAttachment;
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
using Relay.Core.Features.Attachments.Queries.ExportAttachments;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;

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
    private const string EmptyFileMessage = "The file is empty (0 B) and can't be uploaded.";

    [HttpPost("paged")]
    [ProducesResponseType(typeof(AdminAttachmentPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetPagedAttachments([FromBody] AttachmentGridFiltersBo filters)
    {
        var query = new GetPagedAttachmentsQuery(filters);
        var data = await mediator.Send(query);

        return Ok(data);
    }

    /// <summary>The admin list as .xlsx or CSV, same filters and order, at most 10 000 rows.</summary>
    [HttpPost("paged/export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportPagedAttachments(
        [FromBody] AttachmentGridFiltersBo filters,
        [FromQuery] ExportFormat format,
        CancellationToken cancellationToken)
        => await mediator.Send(new ExportAttachmentsQuery(filters, format), cancellationToken);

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
        [FromQuery] string? mode,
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

        if (!await assignmentAuthorizationService.CanOpenAttachmentFilesAsync(assignmentId, User))
            return Forbid();

        var canWrite = await assignmentAuthorizationService.CanWriteAttachmentsAsync(assignmentId, User);
        var userName = User.Identity?.Name ?? User.FindFirst("name")?.Value ?? "User";

        try
        {
            var query = new GetAttachmentEditSessionQuery(id, callerGuid, userName, canWrite, User.IsSuperAdmin(),
                ReadOnly: string.Equals(mode, "view", StringComparison.OrdinalIgnoreCase));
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
    [RequestSizeLimit(AttachmentUploadOptions.MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = AttachmentUploadOptions.MaxUploadRequestBytes)]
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
            return BadRequest(EmptyFileMessage);

        if (file.Length > AttachmentUploadOptions.AttachmentMaxSizeBytes)
        {
            var maxSizeMb = AttachmentUploadOptions.ToDisplayMegabytes(AttachmentUploadOptions.AttachmentMaxSizeBytes);
            return BadRequest($"The attachment is over the {maxSizeMb} MB limit.");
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
    public async Task<IActionResult> DownloadAttachment(int id, CancellationToken cancellationToken, [FromQuery] bool inline = false)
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

        if (!await assignmentAuthorizationService.CanOpenAttachmentFilesAsync(assignmentId, User))
            return Forbid();

        var query = new GetAttachmentDownloadQuery(id);
        var attachment = await mediator.Send(query, cancellationToken);

        if (inline && IsInlinePdf(attachment.DownloadName))
        {
            // The viewer's frame (Relay.Web /files/attachments/{id}): shown, not saved. Only a .pdf, always sent as
            // application/pdf whatever the uploader's browser claimed, so a stored page can never run on our origin.
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(attachment.DownloadName);
            Response.Headers.ContentDisposition = disposition.ToString();
            return File(attachment.Content, PdfContentType, enableRangeProcessing: true);
        }

        return File(attachment.Content, attachment.ContentType, attachment.DownloadName);
    }

    private const string PdfContentType = "application/pdf";

    public static bool IsInlinePdf(string fileName)
        => string.Equals(Path.GetExtension(fileName), ".pdf", StringComparison.OrdinalIgnoreCase);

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
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RestoreAttachment(int id, CancellationToken cancellationToken)
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        try
        {
            await mediator.Send(new RestoreAttachmentCommand(id), cancellationToken);
            return NoContent();
        }
        catch (AttachmentRestoreConflictException ex)
        {
            return Problem(detail: ex.Message, statusCode: StatusCodes.Status409Conflict, title: "Conflict");
        }
    }
}
