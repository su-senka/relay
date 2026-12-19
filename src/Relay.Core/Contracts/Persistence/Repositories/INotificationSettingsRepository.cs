using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface INotificationSettingsRepository
{
    Task<TaskUserNotification?> GetAsync(Guid userId, int assignmentId);
    Task UpsertAsync(Guid userId, int assignmentId, NotificationSettingFlags settings);
}
