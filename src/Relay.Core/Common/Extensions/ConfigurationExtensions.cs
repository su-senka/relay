using Microsoft.Extensions.Configuration;

namespace Relay.Core.Common.Extensions;

public static class ConfigurationExtensions
{
    extension(IConfiguration configuration)
    {
        public List<int>? GetDaysBeforeDueNotificationSettings()
        {
            var data = configuration.GetSection("Application")
                           .GetSection("DaysBeforeDueDateNotification")
                           .Get<List<int>>()
                       ?? null;

            return data;
        }
    }
}
