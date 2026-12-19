using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface INotificationRepository
{
    Task<List<NotificationView>> GetUnreadAsync(Guid userId);

    Task<int> GetUnreadCountAsync(Guid userId);

    Task<List<NotificationView>> GetHistoryAsync(Guid userId, DateTime? beforeCreatedAt, int? beforeId, int take);

    Task<IReadOnlyList<Guid>> TryAddForDispatchAsync(
        string? dispatchKey,
        IReadOnlyCollection<Notification> notifications);

    Task<bool> MarkReadAsync(Guid userId, int id);

    Task<int> MarkAllReadAsync(Guid userId);
}

/// <summary>
/// A notification as the list shows it: with the task's code and name, so a row can say which task
/// it is about (the stored message is the mail subject, which has only the code). Both are null
/// when the notification has no task or the task was deleted.
/// </summary>
public sealed record NotificationView(
    int Id,
    NotificationType Type,
    string Message,
    int? AssignmentId,
    string? AssignmentCode,
    string? AssignmentName,
    DateTime CreatedAt,
    DateTime? ReadAt);
