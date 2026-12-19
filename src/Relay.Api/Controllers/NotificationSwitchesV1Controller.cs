using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Notifications;
using Relay.Core.Extensions;
using Relay.Core.Features.Mentions;

namespace Relay.Api.Controllers;

/// <summary>
/// Notification switches: the app-wide one for super-admins (department admins get a
/// 403), and each user's own in Profilee.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[Authorize]
public class NotificationSwitchesV1Controller(
    INotificationSwitchesStore store, IMentionPreferences preferences, ILoggerFactory loggerFactory) : ControllerBase
{
    private readonly ILogger _audit = loggerFactory.CreateLogger("Relay.Audit");

    public sealed record NotificationSwitchesResponse(bool MentionNotices);

    public sealed record UpdateMentionNoticesRequest(bool MentionNotices);

    [HttpGet("notification-switches")]
    [ProducesResponseType(typeof(NotificationSwitchesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public ActionResult<NotificationSwitchesResponse> Get()
        => User.IsSuperAdmin() ? Ok(new NotificationSwitchesResponse(store.MentionNotices)) : Forbid();

    [HttpPut("notification-switches")]
    [ProducesResponseType(typeof(NotificationSwitchesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public ActionResult<NotificationSwitchesResponse> Set([FromBody] UpdateMentionNoticesRequest request)
    {
        if (!User.IsSuperAdmin())
            return Forbid();

        var before = store.MentionNotices;
        store.SetMentionNotices(request.MentionNotices);
        _audit.LogWarning("AUDIT notification-switches mention {Before} -> {After} by {User}",
            before, request.MentionNotices, User.TryGetGuid(out var guid) ? guid : Guid.Empty);
        return Ok(new NotificationSwitchesResponse(store.MentionNotices));
    }

    /// <summary>The signed-in user's "Mention notifications".</summary>
    [HttpGet("profile/notifications")]
    [ProducesResponseType(typeof(MentionPreferencesResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<MentionPreferencesResponse>> GetMine()
        => User.TryGetGuid(out var me) ? Ok(await preferences.GetAsync(me)) : Unauthorized();

    [HttpPut("profile/notifications")]
    [ProducesResponseType(typeof(MentionPreferencesResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<MentionPreferencesResponse>> SetMine([FromBody] UpdateMentionNoticesRequest request)
        => User.TryGetGuid(out var me) ? Ok(await preferences.SetAsync(me, request.MentionNotices)) : Unauthorized();
}
