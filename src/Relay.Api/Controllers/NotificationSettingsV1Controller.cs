using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;

using Relay.Core.Features.Notifications.Contracts;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notification-settings")]
[Authorize]
public class NotificationSettingsV1Controller(IUnitOfWork unitOfWork) : ControllerBase
{
    [HttpGet("{assignmentId:int}")]
    [ProducesResponseType(typeof(GetNotificationSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GetNotificationSettingsResponse>> Get(int assignmentId)
    {
        var userId = new Guid(User.GetGuid());
        var setting = await unitOfWork.NotificationSettingsRepository.GetAsync(userId, assignmentId);

        return Ok(new GetNotificationSettingsResponse
        {
            AssignmentId = assignmentId,
            Settings = setting is null ? (int)NotificationSettingFlags.All : (int)setting.Settings
        });
    }

    [HttpPut("{assignmentId:int}")]
    [ProducesResponseType(typeof(UpsertNotificationSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UpsertNotificationSettingsResponse>> Upsert(
        int assignmentId,
        [FromBody] UpsertNotificationSettingsRequest request)
    {
        var userId = new Guid(User.GetGuid());
        var flags = (NotificationSettingFlags)request.Settings;

        await unitOfWork.NotificationSettingsRepository.UpsertAsync(userId, assignmentId, flags);

        return Ok(new UpsertNotificationSettingsResponse
        {
            AssignmentId = assignmentId,
            Settings = request.Settings
        });
    }
}
