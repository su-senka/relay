using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface INotificationRepository
{
    Task<List<Notification>> GetUnreadAsync(Guid userId);

    Task<int> GetUnreadCountAsync(Guid userId);

    Task<List<Notification>> GetHistoryAsync(Guid userId, DateTime? beforeCreatedAt, int? beforeId, int take);

    Task<IReadOnlyList<Guid>> TryAddForDispatchAsync(
        string? dispatchKey,
        IReadOnlyCollection<Notification> notifications,
        Func<IReadOnlyList<Guid>, (string Type, string Payload)>? sideEffectFactory = null);

    Task<bool> MarkReadAsync(Guid userId, int id);

    Task<int> MarkAllReadAsync(Guid userId);
}
