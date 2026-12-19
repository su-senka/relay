using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Extensions;

using Relay.Core.Features.Notifications.Contracts;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notifications")]
[Authorize]
public class NotificationsV1Controller(IUnitOfWork unitOfWork) : ControllerBase
{
    private const int DefaultHistoryPageSize = 20;
    private const int MaxHistoryPageSize = 50;

    [HttpGet]
    [ProducesResponseType(typeof(ListNotificationsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ListNotificationsResponse>> List()
    {
        var userId = new Guid(User.GetGuid());
        var notifications = await unitOfWork.NotificationRepository.GetUnreadAsync(userId);

        return Ok(new ListNotificationsResponse
        {
            Items = notifications.Select(ToResponse).ToList()
        });
    }

    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UnreadCountResponse>> UnreadCount()
    {
        var userId = new Guid(User.GetGuid());
        var count = await unitOfWork.NotificationRepository.GetUnreadCountAsync(userId);

        return Ok(new UnreadCountResponse { Count = count });
    }

    [HttpGet("history")]
    [ProducesResponseType(typeof(ListNotificationHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ListNotificationHistoryResponse>> History(
        [FromQuery] DateTime? beforeCreatedAt = null,
        [FromQuery] int? beforeId = null,
        [FromQuery] int take = DefaultHistoryPageSize)
    {
        var userId = new Guid(User.GetGuid());
        var pageSize = Math.Clamp(take, 1, MaxHistoryPageSize);

        var rows = await unitOfWork.NotificationRepository
            .GetHistoryAsync(userId, beforeCreatedAt, beforeId, pageSize);

        var hasMore = rows.Count > pageSize;
        var items = rows.Take(pageSize).Select(ToResponse).ToList();

        return Ok(new ListNotificationHistoryResponse { Items = items, HasMore = hasMore });
    }

    [HttpPut("{id:int}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(int id)
    {
        var userId = new Guid(User.GetGuid());
        var updated = await unitOfWork.NotificationRepository.MarkReadAsync(userId, id);

        return updated ? NoContent() : NotFound();
    }

    [HttpPut("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllRead()
    {
        var userId = new Guid(User.GetGuid());
        await unitOfWork.NotificationRepository.MarkAllReadAsync(userId);

        return NoContent();
    }

    private static NotificationResponse ToResponse(NotificationView n) => new()
    {
        Id = n.Id,
        Type = n.Type.ToString(),
        Message = n.Message,
        AssignmentId = n.AssignmentId,
        AssignmentCode = n.AssignmentCode,
        AssignmentName = n.AssignmentName,

        CreatedAt = DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc),
        IsRead = n.ReadAt != null,
    };
}
