using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class NotificationRepository(RelayContext context) : INotificationRepository
{
    private const int MaxUnreadResults = 100;

    public async Task<List<Notification>> GetUnreadAsync(Guid userId)
    {
        return await context.Notifications
            .Where(x => x.UserId == userId && x.ReadAt == null)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Take(MaxUnreadResults)
            .ToListAsync();
    }

    public async Task<int> GetUnreadCountAsync(Guid userId)
    {
        return await context.Notifications
            .CountAsync(x => x.UserId == userId && x.ReadAt == null);
    }

    public async Task<List<Notification>> GetHistoryAsync(Guid userId, DateTime? beforeCreatedAt, int? beforeId, int take)
    {
        var query = context.Notifications.Where(x => x.UserId == userId);

        if (beforeCreatedAt is { } createdAt && beforeId is { } id)
        {
            query = query.Where(x =>
                x.CreatedAt < createdAt || (x.CreatedAt == createdAt && x.Id < id));
        }

        return await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Take(take + 1)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Guid>> TryAddForDispatchAsync(
        string? dispatchKey,
        IReadOnlyCollection<Notification> notifications,
        Func<IReadOnlyList<Guid>, (string Type, string Payload)>? sideEffectFactory = null)
    {
        if (notifications.Count == 0)
            return [];

        if (string.IsNullOrEmpty(dispatchKey))
        {
            await context.Notifications.AddRangeAsync(notifications);
            var allIds = notifications.Select(n => n.UserId).ToList();
            StageSideEffect(sideEffectFactory, allIds);
            await context.SaveChangesAsync();
            return allIds;
        }

        foreach (var n in notifications)
            n.DispatchKey = dispatchKey;

        var existingUserIds = (await context.Notifications
                .Where(x => x.DispatchKey == dispatchKey)
                .Select(x => x.UserId)
                .ToListAsync())
            .ToHashSet();

        var toInsert = existingUserIds.Count == 0
            ? notifications.ToList()
            : notifications.Where(n => !existingUserIds.Contains(n.UserId)).ToList();

        if (toInsert.Count == 0)
            return [];

        await context.Notifications.AddRangeAsync(toInsert);
        var newIds = toInsert.Select(n => n.UserId).ToList();
        var sideEffect = StageSideEffect(sideEffectFactory, newIds);

        try
        {
            await context.SaveChangesAsync();
            return newIds;
        }
        catch (DbUpdateException)
        {
            foreach (var n in toInsert)
                context.Entry(n).State = EntityState.Detached;
            if (sideEffect is not null)
                context.Entry(sideEffect).State = EntityState.Detached;

            var persisted = (await context.Notifications
                    .Where(x => x.DispatchKey == dispatchKey)
                    .Select(x => x.UserId)
                    .ToListAsync())
                .ToHashSet();

            if (toInsert.Any(n => !persisted.Contains(n.UserId)))
                throw;

            return [];
        }
    }

    private OutboxMessage? StageSideEffect(
        Func<IReadOnlyList<Guid>, (string Type, string Payload)>? factory, IReadOnlyList<Guid> recipients)
    {
        if (factory is null)
            return null;

        var (type, payload) = factory(recipients);
        var message = new OutboxMessage
        {
            CorrelationId = Guid.NewGuid(),
            OccurredAtUtc = DateTime.UtcNow,
            Type = type,
            Payload = payload,
        };
        context.Outbox.Add(message);
        return message;
    }

    public async Task<bool> MarkReadAsync(Guid userId, int id)
    {
        var notification = await context.Notifications
            .SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId);

        if (notification is null)
            return false;

        notification.ReadAt ??= DateTime.UtcNow;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<int> MarkAllReadAsync(Guid userId)
    {
        var now = DateTime.UtcNow;
        return await context.Notifications
            .Where(x => x.UserId == userId && x.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReadAt, now));
    }
}
