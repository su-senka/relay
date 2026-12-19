using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Email;
using Relay.Core.Extensions;

namespace Relay.Api.Controllers;

/// <summary>Outgoing mail: off, on, or limited to an allow-list. Super-admins only; department admins get a 403.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/email-settings")]
[Authorize]
public class EmailSettingsV1Controller(IEmailSettingsStore store, ILoggerFactory loggerFactory) : ControllerBase
{
    private readonly ILogger _audit = loggerFactory.CreateLogger("Relay.Audit");

    public sealed record EmailSettingsResponse(string Mode, int AllowListCount, IReadOnlyList<string> AllowList);

    public sealed record UpdateEmailModeRequest(string Mode);

    [HttpGet]
    [ProducesResponseType(typeof(EmailSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public ActionResult<EmailSettingsResponse> Get()
        => User.IsSuperAdmin() ? Ok(ToResponse()) : Forbid();

    [HttpPut("mode")]
    [ProducesResponseType(typeof(EmailSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public ActionResult<EmailSettingsResponse> SetMode([FromBody] UpdateEmailModeRequest request)
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        if (!Enum.TryParse<EmailMode>(request.Mode, ignoreCase: true, out var mode) || !Enum.IsDefined(mode))
            return Problem("Unknown mode. Allowed values: Off, AllowList, On.", statusCode: StatusCodes.Status400BadRequest);

        var before = store.Get().Mode;
        store.SetMode(mode);
        _audit.LogWarning("AUDIT email-settings mode {Before} -> {After} by {User}", before, mode, Actor());
        return Ok(ToResponse());
    }

    /// <summary>Replaces the allow-list with an uploaded JSON file; nothing changes unless the whole file is valid.</summary>
    [HttpPost("allow-list")]
    [RequestSizeLimit(AllowListParser.MaxBytes + 4096)]
    [ProducesResponseType(typeof(EmailSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<EmailSettingsResponse>> UploadAllowList(IFormFile? file, CancellationToken cancellationToken)
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        if (file is null || file.Length == 0)
            return Problem("Pick a JSON file with the list.", statusCode: StatusCodes.Status400BadRequest);

        if (file.Length > AllowListParser.MaxBytes)
            return Problem("The file is too large (at most 1 MB).", statusCode: StatusCodes.Status400BadRequest);

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);

        var result = AllowListParser.Parse(buffer.ToArray());
        if (!result.IsValid)
            return Problem(string.Join(" ", result.Errors), statusCode: StatusCodes.Status400BadRequest);

        var previous = store.Get().AllowList.Count;
        store.SetAllowList(result.Entries);
        _audit.LogWarning("AUDIT email-allow-list {Before} -> {After} entries by {User}", previous, result.Entries.Count, Actor());
        return Ok(ToResponse());
    }

    private Guid Actor() => User.TryGetGuid(out var guid) ? guid : Guid.Empty;

    private EmailSettingsResponse ToResponse()
    {
        var current = store.Get();
        return new EmailSettingsResponse(current.Mode.ToString(), current.AllowList.Count, current.AllowList);
    }
}
