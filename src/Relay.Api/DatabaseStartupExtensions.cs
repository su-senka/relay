using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Seeding;

namespace Relay.Api;

public static class DatabaseStartupExtensions
{
    private static readonly HashSet<int> TransientStartupErrorNumbers =
    [
        1801,
        4060,
        4064,
        18456,
        -2,
        53, 40, 10060, 10061, 121, 233, 64, 20,
    ];

    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue("Database:MigrateOnStartup", false))
        {
            return;
        }

        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<RelayContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<RelayContext>>();

        await MigrateWithStartupRetryAsync(context, logger);

        if (app.Configuration.GetValue("Database:SeedDemoData", false))
        {
            await DemoDataSeeder.SeedAsync(context, logger);
        }
    }

    private static async Task MigrateWithStartupRetryAsync(RelayContext context, ILogger logger)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        var delay = TimeSpan.FromSeconds(2);
        var attempt = 0;

        while (true)
        {
            attempt++;
            try
            {
                logger.LogInformation("Applying database migrations (attempt {Attempt})...", attempt);
                await context.Database.MigrateAsync();
                return;
            }
            catch (SqlException ex) when (IsTransientStartupError(ex) && DateTime.UtcNow + delay < deadline)
            {
                logger.LogWarning(
                    ex,
                    "Database not ready yet (SQL error {ErrorNumber}); retrying migration in {Delay}s.",
                    ex.Number,
                    delay.TotalSeconds);
                await Task.Delay(delay);
            }
        }
    }

    private static bool IsTransientStartupError(SqlException ex)
    {
        foreach (SqlError error in ex.Errors)
        {
            if (TransientStartupErrorNumbers.Contains(error.Number))
            {
                return true;
            }
        }

        return false;
    }
}
