using Serilog.Events;
using Hangfire;
using Hangfire.Dashboard;
using Relay.Api;
using Relay.Api.Middleware;
using Microsoft.Extensions.Options;
using Relay.Core;
using Relay.Core.Common.Calendar;
using Relay.Core.Extensions;
using Relay.Core.Features.Attachments;
using Relay.Core.Features.Notifications;
using Relay.Infra;
using Relay.Infra.Persistence;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Host.UseSerilog((context, loggerConfiguration) =>
{
    loggerConfiguration
        .WriteTo.Console()
        .WriteTo.Debug()
        .ReadFrom.Configuration(context.Configuration);
}, writeToProviders: true);

builder.Services
    .AddApplication(builder.Configuration)
    .AddInfrastructure(builder.Configuration)
    .AddPresentation(builder.Configuration);

var app = builder.Build();

await app.InitializeDatabaseAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("Relay API")
            .WithOpenApiRoutePattern("/openapi/{documentName}.json")
            .WithTheme(ScalarTheme.Default)
            .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
    });
}

app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/wopi"),
    branch => branch.UseHttpsRedirection());

app.UseWhen(
    ctx => ctx.Request.Path.StartsWithSegments("/wopi"),
    branch => branch.UseMiddleware<WopiIpAllowlistMiddleware>());
app.UseExceptionHandler("/Error", createScopeForErrors: true);
app.MapGlobalExceptionHandler();
app.UseSerilogRequestLogging(options =>
{
    // A request the client abandoned is not a server error.
    options.GetLevel = (http, _, ex) =>
        ex is OperationCanceledException && http.RequestAborted.IsCancellationRequested ? LogEventLevel.Debug
        : ex is not null || http.Response.StatusCode >= 500 ? LogEventLevel.Error
        : LogEventLevel.Information;
});

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new SuperAdminDashboardAuthorization()],
    AppPath = builder.Configuration["ApplicationAddress"]
});

RecurringJob.AddOrUpdate<OutboxProcessor>(
    "outbox-processor",
    processor => processor.ProcessPendingAsync(CancellationToken.None),
    "*/10 * * * * *");

// Deadline reminders once a day at the configured time, in the calendar's time zone (Calendar options).
var calendarOptions = app.Services.GetRequiredService<IOptions<CalendarOptions>>().Value;
var calendar = app.Services.GetRequiredService<IWorkingCalendar>();
RecurringJob.AddOrUpdate<IEmailNotificationService>(
    "check-due-assignments",
    service => service.NotifyAssignmentsDueAsync(CancellationToken.None),
    $"{calendarOptions.ReminderTime.Minute} {calendarOptions.ReminderTime.Hour} * * *",
    new RecurringJobOptions { TimeZone = calendar.TimeZone });

RecurringJob.AddOrUpdate<AttachmentStorageAuditJob>(
    "attachment-storage-audit",
    job => job.RunAsync(CancellationToken.None),
    "30 3 * * *");

app.MapControllers();
app.MapDefaultEndpoints();

app.MapHealthChecks("/healthz", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResultStatusCodes =
    {
        [Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Healthy] = StatusCodes.Status200OK,
        [Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Degraded] = StatusCodes.Status200OK,
        [Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable
    },
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            totalDurationMs = (long)report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                data = e.Value.Data.Count > 0 ? e.Value.Data : null
            })
        });
    }
});

app.Run();

file sealed class SuperAdminDashboardAuthorization : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var user = context.GetHttpContext().User;
        return user.Identity?.IsAuthenticated == true && user.IsSuperAdmin();
    }
}
