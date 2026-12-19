using Microsoft.Extensions.Options;
using Relay.Core.Common.Calendar;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using System.Reflection;
using FluentValidation;
using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Relay.Core.Common.Behaviors;
using Relay.Core.Features.Assignments;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Attachments;
using Relay.Core.Features.Sections.Mapping;
using Relay.Core.Features.Comments.Idempotency;
using Relay.Core.Features.Comments.Mapping;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Overview;
using Relay.Core.Features.Profile;
using Relay.Core.Features.Teams;
using Relay.Core.Features.Departments.Authorization;
using Relay.Core.Features.Departments.Mapping;

namespace Relay.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<EmailNotificationOptions>()
            .Bind(configuration.GetSection(EmailNotificationOptions.SectionName))
            .PostConfigure(o =>
            {
                // Mail links point at the app's own address unless a dedicated one is set.
                if (string.IsNullOrWhiteSpace(o.BaseUrl))
                    o.BaseUrl = configuration["ApplicationAddress"] ?? string.Empty;
            });

        services
            .AddOptions<CalendarOptions>()
            .Bind(configuration.GetSection(CalendarOptions.SectionName))
            .Validate(o => HolidaySets.IsKnown(o.Holidays),
                $"Calendar:Holidays must be one of: {string.Join(", ", HolidaySets.Names)}.")
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZone, out _),
                "Calendar:TimeZone is not a known time zone id (for example UTC or Europe/Prague).")
            .ValidateOnStart();
        services.AddSingleton<IWorkingCalendar>(sp => new WorkingCalendar(sp.GetRequiredService<IOptions<CalendarOptions>>().Value));

        services
            .AddOptions<ProfilePhotoOptions>()
            .Bind(configuration.GetSection(ProfilePhotoOptions.SectionName))
            .Validate(
                o => o.MaxUploadBytes > 0 && o.EdgePixels is > 0 and <= 1024 && o.JpegQuality is >= 1 and <= 100
                     && o.MinEdgePixels is > 0 && o.MinEdgePixels <= o.EdgePixels,
                "ProfilePhoto options are out of range (MaxUploadBytes > 0, 0 < EdgePixels <= 1024, 1 <= JpegQuality <= 100, 0 < MinEdgePixels <= EdgePixels).")
            .ValidateOnStart();

        services.AddMessaging(typeof(ServiceCollectionExtensions).Assembly);

        services.AddValidatorsFromAssembly(typeof(ServiceCollectionExtensions).Assembly);
        services.AddAuthorizersFromAssembly(typeof(ServiceCollectionExtensions).Assembly);

        services.AddTransient(
            typeof(IPipelineBehavior<,>),
            typeof(ValidationBehavior<,>));

        services.AddTransient(
            typeof(IPipelineBehavior<,>),
            typeof(AuthorizationBehavior<,>));

        services.AddTransient(
            typeof(IPipelineBehavior<,>),
            typeof(TeamFilterAccessBehavior<,>));

        services.AddScoped<IAssignmentDomainService, AssignmentDomainService>();
        services.AddScoped<InlineEditSession>();
        services.AddScoped<IRichRefNormalizer, RichRefNormalizer>();
        services.AddScoped<Relay.Core.Features.Refs.IRefScope, Relay.Core.Features.Refs.RefScope>();
        services.AddScoped<Relay.Core.Features.Mentions.MentionOutcome>();
        services.AddScoped<Relay.Core.Features.Mentions.IMentionService, Relay.Core.Features.Mentions.MentionService>();
        services.AddScoped<Relay.Core.Features.Mentions.IMentionPreferences, Relay.Core.Features.Mentions.MentionPreferences>();
        services.AddScoped<ChildOwnerSelector>();
        services.AddScoped<IAssignmentAuthorizationService, AssignmentAuthorizationService>();

        // Scoped: it memoises the per-request lock and involvement fetch, so every read in one
        // request shares the same two queries.
        services.AddScoped<IAssignmentVisibilityResolver, AssignmentVisibilityResolver>();
        services.AddScoped<IDepartmentAuthorizationService, DepartmentAuthorizationService>();
        services.AddScoped<ITeamAccess, TeamAccess>();
        services.AddScoped<IPersonOverviewService, PersonOverviewService>();
        // Today's date for the reminders comes from here, so tests can fix the clock.
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IEmailNotificationService, EmailNotificationService>();
        services.AddScoped<AttachmentStorageAuditJob>();
        services.AddSingleton<ICommentIdempotency, CommentIdempotency>();

        services.AddScoped<ISectionsMapper, SectionsMapper>();
        services.AddScoped<ICommentsMapper, CommentsMapper>();
        services.AddScoped<IPersonsMapper, PersonsMapper>();
        services.AddScoped<IDepartmentsMapper, DepartmentsMapper>();

        return services;
    }

    private static IServiceCollection AddAuthorizersFromAssembly(this IServiceCollection services, Assembly assembly)
    {
        var registrations = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAuthorizer<>))
                .Select(i => (Service: i, Implementation: t)))
            .ToList();

        foreach (var (service, implementation) in registrations)
            services.AddScoped(service, implementation);

        ValidateCommandAuthorizationCoverage(assembly, registrations.Select(r => r.Service));

        return services;
    }

    private static void ValidateCommandAuthorizationCoverage(Assembly assembly, IEnumerable<Type> authorizerServices)
    {
        var authorizedCommands = authorizerServices
            .Select(s => s.GetGenericArguments()[0])
            .ToHashSet();

        var uncovered = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                        && t.Name.EndsWith("Command", StringComparison.Ordinal)
                        && typeof(IBaseRequest).IsAssignableFrom(t))
            .Where(t => !authorizedCommands.Contains(t)
                        && !typeof(ISelfAuthorizedCommand).IsAssignableFrom(t))
            .Select(t => t.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        if (uncovered.Count > 0)
            throw new InvalidOperationException(
                "Fail-closed authorization coverage: the following command(s) have neither a registered " +
                $"IAuthorizer<> nor the {nameof(ISelfAuthorizedCommand)} marker: {string.Join(", ", uncovered)}. " +
                "Register an authorizer for each, or mark it ISelfAuthorizedCommand if it is authorized by " +
                "self-scoping (target derived from the caller's identity) or an inline controller check.");
    }
}
