using Microsoft.Extensions.DependencyInjection.Extensions;
using MailKit.Net.Smtp;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Relay.Core.Common.Extensions;
using Relay.Core.Common.Jobs;
using Microsoft.Extensions.Logging;
using Relay.Core.Contracts.Email;
using Relay.Core.Contracts.Excel;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Imaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Manual;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Contracts.Wopi;
using Relay.Infra.Email;
using Relay.Infra.Email.Configuration;
using Relay.Infra.Excel;
using Relay.Infra.FileStorage;
using Relay.Infra.People;
using Relay.Infra.FileStorage.Configuration;
using Relay.Infra.Imaging;
using Relay.Infra.Wopi;
using Relay.Infra.Manual;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Jobs;
using Relay.Infra.Persistence.Repositories;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Hangfire;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Core.Common.Security;

namespace Relay.Infra;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(RelayContext.ConnectionStringKey)
            ?? throw new ArgumentNullException(
                nameof(configuration),
                $"Connection string '{RelayContext.ConnectionStringKey}' is not configured.");

        AddOptions(services, configuration);
        AddHttpClients(services, configuration);
        AddDatabase(services, connectionString);
        AddRepositories(services);
        AddFileStorage(services, configuration);
        AddWopi(services, configuration);
        AddEmail(services, configuration);
        AddExcel(services);
        AddPeople(services);
        AddHangfire(services, connectionString);

        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserAccessor, HttpCurrentUserAccessor>();

        services.AddScoped<ICurrentUserPrincipal, HttpCurrentUserPrincipal>();
        services.AddScoped<IAuditContext, AuditContext>();
        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddScoped<IAssignmentHistoryService, AssignmentHistoryService>();
        services.AddScoped<OutboxProcessor>();

        return services;
    }

    private static void AddOptions(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SmtpSettings>(
            configuration.GetSection(SmtpSettings.SectionName));
    }

    private static void AddHttpClients(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient();
        services.AddHttpContextAccessor();
    }

    private static void AddDatabase(IServiceCollection services, string connectionString)
    {
        // Scoped factory: handlers use the scoped context, the people directory needs its own
        // contexts for concurrent lookups. Both share the audit interceptor.
        services.AddDbContextFactory<RelayContext>((sp, options) =>
        {
            options
                .UseSqlServer(connectionString, o => o.UseHierarchyId())
                .ConfigureWarnings(wrn => wrn.Ignore(CoreEventId.NavigationBaseIncludeIgnored))
                .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
            // Parameter values (personal data) in logs: development only.
            if (sp.GetRequiredService<IHostEnvironment>().IsDevelopment())
                options.EnableSensitiveDataLogging().EnableDetailedErrors();
        }, ServiceLifetime.Scoped);
        services.AddScoped<IWopiLockDbContext>(sp => sp.GetRequiredService<RelayContext>());
    }

    private static void AddRepositories(IServiceCollection services)
    {
        services.AddScoped<IAssignmentRepository, AssignmentRepository>();
        services.AddScoped<IAttachmentsRepository, AttachmentsRepository>();
        services.AddScoped<ICategoriesRepository, CategoriesRepository>();
        services.AddScoped<ISectionsRepository, SectionsRepository>();
        services.AddScoped<ICommentsRepo, CommentsRepository>();
        services.AddScoped<IPositionsRepository, PositionsRepository>();
        services.AddScoped<INotificationSettingsRepository, NotificationSettingsRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IProfilePhotoRepository, ProfilePhotoRepository>();
        services.AddScoped<IPeopleRepository, PeopleRepository>();
        services.AddScoped<ITeamRepository, TeamRepository>();
        services.AddScoped<IReservationsRepository, ReservationsRepository>();
        services.AddScoped<ITagRepository, TagRepository>();
        services.AddScoped<IDepartmentsRepository, DepartmentsRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
    }

    private static void AddFileStorage(IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<FileStorageOptions>()
            .Bind(configuration.GetSection(FileStorageOptions.SectionName));

        services.AddScoped<LocalFileStorageService>();
        services.AddScoped<IFileStorageService>(sp => sp.GetRequiredService<LocalFileStorageService>());

        services.AddScoped<IFileStorageInventory>(sp => sp.GetRequiredService<LocalFileStorageService>());

        // The manual lives on the attachments volume, like email-settings.json, whatever the provider.
        services.AddSingleton<IManualStore>(sp =>
        {
            var root = configuration[$"{FileStorageOptions.SectionName}:Root"];
            var path = Path.Combine(string.IsNullOrWhiteSpace(root) ? AppContext.BaseDirectory : root, ManualStore.FileName);
            return new ManualStore(path, sp.GetRequiredService<ILogger<ManualStore>>());
        });
    }

    private static void AddWopi(IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<WopiOptions>()
            .Bind(configuration.GetSection(WopiOptions.SectionName))
            .Validate<IHostEnvironment>(
                (options, environment) => IsAcceptableTokenSecret(options.TokenSecret, environment),
                $"Wopi:TokenSecret must be a strong random secret (>= {WopiOptions.MinimumSecretLength} chars, " +
                "not the local-dev default) outside Development. " +
                "Generate one with: openssl rand -base64 48")
            .ValidateOnStart();

        services.AddMemoryCache();
        services.AddSingleton<IWopiTokenService, WopiTokenService>();

        services.AddScoped<IWopiLockStore, SqlWopiLockStore>();
        services.AddHttpClient<IWopiEditorUrlResolver, CollaboraDiscoveryService>();
    }

    private static bool IsAcceptableTokenSecret(string secret, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
            return true;

        if (string.IsNullOrWhiteSpace(secret))
            return false;

        return secret != WopiOptions.InsecureDevelopmentSecret
            && secret.Length >= WopiOptions.MinimumSecretLength;
    }

    private static void AddEmail(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(sp =>
        {
            var root = configuration["FileStorage:Root"];
            var path = configuration["SmtpSettings:RuntimeSettingsPath"]
                       ?? Path.Combine(string.IsNullOrWhiteSpace(root) ? AppContext.BaseDirectory : root, "email-settings.json");
            return new EmailSettingsStore(path, sp.GetRequiredService<IOptions<SmtpSettings>>(), sp.GetRequiredService<ILogger<EmailSettingsStore>>());
        });
        services.AddSingleton<IEmailSettingsStore>(sp => sp.GetRequiredService<EmailSettingsStore>());
        // the app-wide "Mention" switch, next to the e-mail mode.
        services.AddSingleton<Relay.Core.Contracts.Notifications.INotificationSwitchesStore>(sp =>
        {
            var root = configuration["FileStorage:Root"];
            var path = Path.Combine(string.IsNullOrWhiteSpace(root) ? AppContext.BaseDirectory : root, "notification-switches.json");
            return new Relay.Infra.Notifications.NotificationSwitchesStore(path, sp.GetRequiredService<ILogger<Relay.Infra.Notifications.NotificationSwitchesStore>>());
        });
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<ISmtpClient, TolerantSmtpClient>(sp =>
        {
            var settings = sp.GetRequiredService<IOptions<SmtpSettings>>().Value;
            return new TolerantSmtpClient(sp.GetRequiredService<ILogger<TolerantSmtpClient>>())
            {
                ServerCertificateValidationCallback = BuildCertificateValidator(settings)
            };
        });

        services.AddScoped<IAssignmentEditedNotifier>(sp =>
            (IAssignmentEditedNotifier)sp.GetRequiredService<IEmailNotificationService>());
    }

    private static void AddExcel(IServiceCollection services)
    {
        services.AddTransient<IExcelService, ExcelService>();
    }

    private static void AddPeople(IServiceCollection services)
    {
        services.AddMemoryCache();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IPeopleDirectory, PeopleDirectory>();
        services.AddScoped<IPersonSignInSync, PersonSignInSync>();
    }

    private static void AddHangfire(IServiceCollection services, string connectionString)
    {
        var dispatchContext = new HangfireDispatchContext();
        services.AddSingleton<ICurrentDispatchContext>(dispatchContext);

        services.AddHangfire(opt =>
        {
            opt
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseFilter(dispatchContext)
                .UseSqlServerStorage(connectionString)
                .UseTypeResolver(typeName =>
                {
                    var remapped = typeName
                        .Replace("PP.Application", "Relay.Core")
                        .Replace("PP.Services", "Relay.Infra")
                        .Replace("PP.Core", "Relay.Core")
                        .Replace("PP.Infra", "Relay.Infra");

                    return Type.GetType(remapped) ?? Type.GetType(typeName);
                });
        });

        services.AddHangfireServer(options =>
            options.SchedulePollingInterval = TimeSpan.FromSeconds(10));
    }

    private static RemoteCertificateValidationCallback BuildCertificateValidator(SmtpSettings settings)
    {
        return (_, cert, chain, sslPolicyErrors) =>
        {
            if (cert is null)
                return false;

            var trustedAuthorities = settings.TrustedAuthorities
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim())
                .ToArray();

            if (trustedAuthorities.Length == 0)
                return false;

            var certificate = cert as X509Certificate2 ?? new X509Certificate2(cert);
            var authoritySubjects = new List<string> { certificate.Issuer };

            if (chain is not null)
                authoritySubjects.AddRange(chain.ChainElements.Select(e => e.Certificate.Subject));

            var authorityMatched = authoritySubjects.Any(subject =>
                trustedAuthorities.Any(trusted =>
                    subject.Equals(trusted, StringComparison.OrdinalIgnoreCase) ||
                    subject.Contains(trusted, StringComparison.OrdinalIgnoreCase)));

            return authorityMatched && sslPolicyErrors == SslPolicyErrors.None;
        };
    }
}
