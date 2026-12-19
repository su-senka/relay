using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Manual;
using Relay.Core.Extensions;

namespace Relay.Api.Controllers;

/// <summary>
/// The user manual (Manual): one PDF on the server. Every signed-in user reads it; only a super-admin
/// uploads (replacing the old one) or deletes it, in Admin → App → Manual.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/manual")]
[Authorize]
public class ManualV1Controller(IManualStore store, ILoggerFactory loggerFactory) : ControllerBase
{
    public const string DownloadName = "Manual.pdf";

    /// <summary>The upload request: the PDF plus room for the multipart envelope.</summary>
    public const long MaxUploadRequestBytes = IManualStore.MaxBytes + 1024 * 1024;

    private readonly ILogger _audit = loggerFactory.CreateLogger("Relay.Audit");

    /// <summary><c>Exists</c> false means no manual: the side navigation hides "Manual".</summary>
    public sealed record ManualInfoResponse(bool Exists, long? SizeBytes, DateTime? UploadedUtc);

    [HttpGet("info")]
    [ProducesResponseType(typeof(ManualInfoResponse), StatusCodes.Status200OK)]
    public ActionResult<ManualInfoResponse> GetInfo() => Ok(ToResponse(store.GetInfo()));

    /// <summary>The PDF itself, inline, so the browser shows it rather than saving it.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult Get()
    {
        var stream = store.OpenRead();
        if (stream is null)
            return Problem("No manual is uploaded yet.", statusCode: StatusCodes.Status404NotFound);

        // A replaced manual must not come back from a cache.
        Response.Headers.CacheControl = "no-store";
        Response.Headers.ContentDisposition = $"inline; filename=\"{DownloadName}\"";
        return File(stream, "application/pdf", enableRangeProcessing: true);
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
    [ProducesResponseType(typeof(ManualInfoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ManualInfoResponse>> Upload(IFormFile? file, CancellationToken cancellationToken)
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        if (file is null || file.Length == 0)
            return Problem("Pick the manual's PDF file.", statusCode: StatusCodes.Status400BadRequest);

        if (file.Length > IManualStore.MaxBytes)
            return Problem($"The file is too large (at most {IManualStore.MaxBytes / (1024 * 1024)} MB).",
                statusCode: StatusCodes.Status400BadRequest);

        await using (var head = file.OpenReadStream())
        {
            var buffer = new byte[1024];
            var read = await head.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
            if (!IManualStore.LooksLikePdf(buffer.AsSpan(0, read)))
                return Problem("The file isn't a PDF. The manual is uploaded as a PDF.", statusCode: StatusCodes.Status400BadRequest);
        }

        var before = store.GetInfo();
        await using (var content = file.OpenReadStream())
        {
            await store.SaveAsync(content, cancellationToken);
        }

        _audit.LogWarning("AUDIT manual {Action} ({Bytes} bytes, file {FileName}) by {User}",
            before is null ? "uploaded" : "replaced", file.Length, file.FileName, Actor());
        return Ok(ToResponse(store.GetInfo()));
    }

    [HttpDelete]
    [ProducesResponseType(typeof(ManualInfoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public ActionResult<ManualInfoResponse> Delete()
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        if (store.GetInfo() is not null)
        {
            store.Delete();
            _audit.LogWarning("AUDIT manual deleted by {User}", Actor());
        }

        return Ok(ToResponse(null));
    }

    private Guid Actor() => User.TryGetGuid(out var guid) ? guid : Guid.Empty;

    private static ManualInfoResponse ToResponse(ManualInfo? info)
        => info is null ? new ManualInfoResponse(false, null, null) : new ManualInfoResponse(true, info.Length, info.UploadedUtc);
}
