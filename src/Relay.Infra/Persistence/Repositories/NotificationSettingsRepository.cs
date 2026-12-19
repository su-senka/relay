using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class NotificationSettingsRepository(RelayContext context) : INotificationSettingsRepository
{
    public async Task<TaskUserNotification?> GetAsync(Guid userId, int assignmentId)
    {
        return await context.TaskUserNotifications
            .SingleOrDefaultAsync(x => x.UserId == userId && x.TaskId == assignmentId);
    }

    public async Task UpsertAsync(Guid userId, int assignmentId, NotificationSettingFlags settings)
    {
        var existing = await context.TaskUserNotifications
            .SingleOrDefaultAsync(x => x.UserId == userId && x.TaskId == assignmentId);

        if (existing is null)
        {
            context.TaskUserNotifications.Add(new TaskUserNotification
            {
                UserId = userId,
                TaskId = assignmentId,
                Settings = settings
            });
        }
        else
        {
            existing.Settings = settings;
        }

        await context.SaveChangesAsync();
    }
}
