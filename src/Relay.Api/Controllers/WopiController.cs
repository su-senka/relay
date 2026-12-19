using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Attachments;

namespace Relay.Api.Controllers;

[ApiController]
[Route("wopi/files")]
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
public class WopiController(
    IUnitOfWork unitOfWork,
    IFileStorageService fileStorage,
    IWopiTokenService tokenService,
    IWopiLockStore lockStore,
    IAssignmentAuthorizationService assignmentAuthorizationService,
    IOptions<WopiOptions> wopiOptions,
    ILogger<WopiController> logger) : ControllerBase
{
    private const string WopiLockHeader = "X-WOPI-Lock";
    private const string WopiOldLockHeader = "X-WOPI-OldLock";
    private const string WopiOverrideHeader = "X-WOPI-Override";
    private const string WopiItemVersionHeader = "X-WOPI-ItemVersion";

    private static readonly JsonSerializerOptions PascalCaseJson = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    [HttpGet("{id:int}")]
    public async Task<IActionResult> CheckFileInfo(int id, [FromQuery(Name = "access_token")] string? accessToken,
        CancellationToken cancellationToken)
    {
        var (payload, attachment, error) = await AuthorizeAsync(id, accessToken);
        if (error is not null)
            return error;

        var (length, lastWriteUtc) = await fileStorage.GetInfoAsync(attachment!.FilePath, cancellationToken);
        var frontendOrigin = wopiOptions.Value.FrontendOrigin;
        var canWrite = await CanWriteNowAsync(payload!, attachment);

        return new JsonResult(new
        {
            BaseFileName = attachment.Name,
            Size = length,
            // Collabora only needs it to change when the file does; PutFile rewrites the file, so its mtime moves.
            Version = $"{length}-{lastWriteUtc.Ticks}",
            OwnerId = attachment.AuthorGuid.ToString(),
            UserId = payload!.UserGuid.ToString(),
            UserFriendlyName = payload.UserName,
            UserCanWrite = canWrite,
            ReadOnly = !canWrite,
            SupportsUpdate = true,
            SupportsLocks = true,
            SupportsGetLock = true,
            UserCanNotWriteRelative = true,

            PostMessageOrigin = string.IsNullOrWhiteSpace(frontendOrigin) ? null : frontendOrigin
        }, PascalCaseJson);
    }

    [HttpGet("{id:int}/contents")]
    public async Task<IActionResult> GetFile(int id, [FromQuery(Name = "access_token")] string? accessToken,
        CancellationToken cancellationToken)
    {
        var (_, attachment, error) = await AuthorizeAsync(id, accessToken);
        if (error is not null)
            return error;

        var content = await fileStorage.OpenReadAsync(attachment!.FilePath, cancellationToken);

        return File(content, "application/octet-stream");
    }

    [HttpPost("{id:int}/contents")]
    [RequestSizeLimit(AttachmentUploadOptions.DefaultAttachmentMaxSizeBytes)]
    public async Task<IActionResult> PutFile(int id, [FromQuery(Name = "access_token")] string? accessToken,
        CancellationToken cancellationToken)
    {
        var (payload, attachment, error) = await AuthorizeAsync(id, accessToken);
        if (error is not null)
            return error;

        if (!await CanWriteNowAsync(payload!, attachment!))
            return StatusCode(StatusCodes.Status403Forbidden);

        var currentLock = await lockStore.GetLockAsync(id, cancellationToken);
        var requestLock = Request.Headers[WopiLockHeader].ToString();
        if (currentLock is not null && currentLock != requestLock)
        {
            Response.Headers[WopiLockHeader] = currentLock;
            return Conflict();
        }

        await fileStorage.ReplaceFileAsync(attachment!.FilePath, Request.Body, cancellationToken);

        // The stored length, not the request's: chunked uploads carry no reliable Content-Length.
        attachment.SizeBytes = (await fileStorage.GetInfoAsync(attachment.FilePath, cancellationToken)).Length;
        attachment.DateModified = DateTime.UtcNow;
        attachment.ModifiedByGuid = payload!.UserGuid;
        await unitOfWork.AttachmentsRepository.UpdateAsync(attachment);

        logger.LogInformation(
            "WOPI PutFile: attachment {AttachmentId} saved by {UserName} ({UserGuid})",
            id, payload.UserName, payload.UserGuid);

        Response.Headers[WopiItemVersionHeader] = DateTimeOffset.UtcNow.UtcTicks.ToString();
        return Ok();
    }

    [HttpPost("{id:int}")]
    public async Task<IActionResult> LockOperations(
        int id,
        [FromQuery(Name = "access_token")] string? accessToken,
        CancellationToken cancellationToken)
    {
        var (payload, attachment, error) = await AuthorizeAsync(id, accessToken);
        if (error is not null)
            return error;

        var operation = Request.Headers[WopiOverrideHeader].ToString();

        // Taking or keeping a lock is the start of a write; releasing or reading one is not.
        if (operation is "LOCK" or "REFRESH_LOCK" && !await CanWriteNowAsync(payload!, attachment!))
            return StatusCode(StatusCodes.Status403Forbidden);
        var lockId = Request.Headers[WopiLockHeader].ToString();
        var oldLockId = Request.Headers[WopiOldLockHeader].ToString();

        switch (operation)
        {
            case "LOCK" when string.IsNullOrEmpty(oldLockId):
                return await LockResult(await lockStore.TryLockAsync(id, lockId, cancellationToken), id, cancellationToken);

            case "LOCK":
                return await LockResult(await lockStore.TryRelockAsync(id, oldLockId, lockId, cancellationToken), id, cancellationToken);

            case "REFRESH_LOCK":
                return await LockResult(await lockStore.TryLockAsync(id, lockId, cancellationToken), id, cancellationToken);

            case "UNLOCK":
                return await LockResult(await lockStore.TryUnlockAsync(id, lockId, cancellationToken), id, cancellationToken);

            case "GET_LOCK":
                Response.Headers[WopiLockHeader] = await lockStore.GetLockAsync(id, cancellationToken) ?? string.Empty;
                return Ok();

            default:
                return StatusCode(StatusCodes.Status501NotImplemented);
        }
    }

    /// <summary>
    /// The token's write right is only what was true when the session opened (it lives
    /// <see cref="WopiOptions.TokenLifetimeMinutes"/>). Someone removed from the task since then
    /// must lose write in the open session too, so every write re-checks the task's current rule
    ///.
    /// </summary>
    private async Task<bool> CanWriteNowAsync(WopiTokenPayload payload, Relay.Core.Domain.Entities.Attachment attachment)
    {
        if (!payload.CanWrite)
            return false;

        var canWrite = await assignmentAuthorizationService.CanWriteAttachmentsAsync(attachment.AssignmentId, PrincipalOf(payload));
        if (!canWrite)
            logger.LogInformation(
                "WOPI: {UserGuid} no longer has write on attachment {AttachmentId}; session is read-only",
                payload.UserGuid, attachment.Id);
        return canWrite;
    }

    private static ClaimsPrincipal PrincipalOf(WopiTokenPayload payload)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, payload.UserGuid.ToString("D")) };
        if (payload.IsSuperAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "wopi"));
    }

    private async Task<IActionResult> LockResult(bool success, int id, CancellationToken cancellationToken)
    {
        if (success)
            return Ok();

        Response.Headers[WopiLockHeader] = await lockStore.GetLockAsync(id, cancellationToken) ?? string.Empty;
        return Conflict();
    }

    private async Task<(WopiTokenPayload? Payload, Relay.Core.Domain.Entities.Attachment? Attachment, IActionResult? Error)>
        AuthorizeAsync(int id, string? accessToken)
    {
        var payload = accessToken is null ? null : tokenService.ValidateToken(accessToken);
        if (payload is null || payload.AttachmentId != id)
        {
            logger.LogWarning("WOPI request rejected: invalid or mismatched access token for file {AttachmentId}", id);
            return (null, null, Unauthorized());
        }

        try
        {
            var attachment = await unitOfWork.AttachmentsRepository.GetByIdAsync(id);
            if (attachment.IsHidden)
                return (payload, null, NotFound());

            // The token only proves the session opened with read rights; re-check them on every call
            // (answered as 404, like a hidden file, so existence is not revealed).
            if (!await assignmentAuthorizationService.CanOpenAttachmentFilesAsync(attachment.AssignmentId, PrincipalOf(payload)))
            {
                logger.LogInformation(
                    "WOPI: {UserGuid} no longer has read on attachment {AttachmentId}; refused",
                    payload.UserGuid, id);
                return (payload, null, NotFound());
            }

            return (payload, attachment, null);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return (payload, null, NotFound());
        }
    }
}
