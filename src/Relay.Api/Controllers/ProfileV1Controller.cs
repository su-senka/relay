using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Relay.Core.Contracts.Imaging.Exceptions;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Profile;
using Relay.Core.Features.Profile.Commands.DeleteProfilePhoto;
using Relay.Core.Features.Profile.Commands.SetProfilePhoto;
using Relay.Core.Features.Profile.Contracts.Commands.SetProfilePhoto;
using Relay.Core.Features.Profile.Contracts.Queries.GetPhotoVersions;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/profile")]
[Authorize]
public class ProfileV1Controller(
    IMediator mediator,
    IUnitOfWork unitOfWork,
    IOptions<ProfilePhotoOptions> options)
    : ControllerBase
{
    [HttpPut("photo")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(SetProfilePhotoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SetProfilePhotoResponse>> SetPhoto(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest("Image must be provided.");

        var maxBytes = options.Value.MaxUploadBytes;
        if (file.Length > maxBytes)
            return BadRequest($"The image exceeds the maximum allowed size of {ProfilePhotoOptions.ToDisplayMegabytes(maxBytes)} MB.");

        if (!Guid.TryParse(User.GetGuid(), out var callerGuid))
            return Unauthorized();

        byte[] raw;
        await using (var buffer = new MemoryStream())
        {
            await file.CopyToAsync(buffer, cancellationToken);
            raw = buffer.ToArray();
        }

        try
        {
            var response = await mediator.Send(new SetProfilePhotoCommand(callerGuid, raw), cancellationToken);
            return Ok(response);
        }
        catch (InvalidImageException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("photo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeletePhoto(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.GetGuid(), out var callerGuid))
            return Unauthorized();

        await mediator.Send(new DeleteProfilePhotoCommand(callerGuid), cancellationToken);
        return NoContent();
    }

    [HttpPost("photo-versions")]
    [ProducesResponseType(typeof(GetPhotoVersionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GetPhotoVersionsResponse>> GetPhotoVersions(
        [FromBody] GetPhotoVersionsRequest request,
        CancellationToken cancellationToken)
    {
        const int maxGuids = 200;
        var guids = (request.Guids ?? [])
            .Where(g => g != Guid.Empty)
            .Distinct()
            .Take(maxGuids)
            .ToList();

        if (guids.Count == 0)
            return Ok(new GetPhotoVersionsResponse { Versions = [] });

        var versions = await unitOfWork.ProfilePhotoRepository.GetVersionsAsync(guids, cancellationToken);

        return Ok(new GetPhotoVersionsResponse
        {
            Versions = versions.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
        });
    }

    [HttpGet("{guid:guid}/photo")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(Guid guid, CancellationToken cancellationToken)
    {
        var version = await unitOfWork.ProfilePhotoRepository.GetVersionAsync(guid, cancellationToken);
        if (version is null)
            return NotFound();

        var etag = new EntityTagHeaderValue($"\"{version.Value}\"");

        var ifNoneMatch = Request.GetTypedHeaders().IfNoneMatch;
        if (ifNoneMatch.Count > 0 && ifNoneMatch.Any(t => t.Compare(etag, useStrongComparison: false)))
            return StatusCode(StatusCodes.Status304NotModified);

        var photo = await unitOfWork.ProfilePhotoRepository.GetAsync(guid, cancellationToken);
        if (photo is null)
            return NotFound();

        var responseHeaders = Response.GetTypedHeaders();
        responseHeaders.ETag = etag;
        responseHeaders.CacheControl = new CacheControlHeaderValue
        {
            Private = true,
            MaxAge = TimeSpan.FromHours(1),
            MustRevalidate = true,
        };

        return File(photo.Bytes, photo.ContentType);
    }
}
