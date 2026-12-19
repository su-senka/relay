using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Wopi;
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

        var bytes = await fileStorage.GetFileAsync(attachment!.FilePath, cancellationToken);
        var frontendOrigin = wopiOptions.Value.FrontendOrigin;

        return new JsonResult(new
        {
            BaseFileName = attachment.Name,
            Size = bytes.LongLength,
            Version = Convert.ToHexString(SHA256.HashData(bytes)),
            OwnerId = attachment.AuthorGuid.ToString(),
            UserId = payload!.UserGuid.ToString(),
            UserFriendlyName = payload.UserName,
            UserCanWrite = payload.CanWrite,
            ReadOnly = !payload.CanWrite,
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

        var bytes = await fileStorage.GetFileAsync(attachment!.FilePath, cancellationToken);

        return File(bytes, "application/octet-stream");
    }

    [HttpPost("{id:int}/contents")]
    [RequestSizeLimit(AttachmentUploadOptions.AttachmentMaxSizeBytes)]
    public async Task<IActionResult> PutFile(int id, [FromQuery(Name = "access_token")] string? accessToken,
        CancellationToken cancellationToken)
    {
        var (payload, attachment, error) = await AuthorizeAsync(id, accessToken);
        if (error is not null)
            return error;

        if (!payload!.CanWrite)
            return StatusCode(StatusCodes.Status403Forbidden);

        var currentLock = await lockStore.GetLockAsync(id, cancellationToken);
        var requestLock = Request.Headers[WopiLockHeader].ToString();
        if (currentLock is not null && currentLock != requestLock)
        {
            Response.Headers[WopiLockHeader] = currentLock;
            return Conflict();
        }

        await fileStorage.ReplaceFileAsync(attachment!.FilePath, Request.Body, cancellationToken);

        attachment.DateModified = DateTime.UtcNow;
        attachment.ModifiedByGuid = payload.UserGuid;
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
        var (_, _, error) = await AuthorizeAsync(id, accessToken);
        if (error is not null)
            return error;

        var operation = Request.Headers[WopiOverrideHeader].ToString();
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

            return (payload, attachment, null);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return (payload, null, NotFound());
        }
    }
}
