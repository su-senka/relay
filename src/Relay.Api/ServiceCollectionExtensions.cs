using System.Security.Claims;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Relay.Api.Authentication;
using Relay.Api.HealthChecks;

namespace Relay.Api;

public static class ServiceCollectionExtensions
{
    public const string SearchRateLimitPolicy = "search";

    public static void AddPresentation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers()
            .AddJsonOptions(options =>

                options.JsonSerializerOptions.Converters.Add(new Serialization.UtcDateTimeConverter()));

        // Asp.Versioning.OpenApi has no .NET 11 build yet; the built-in generator reads the
        // explorer's "v1" group instead.
        services.AddOpenApi("v1", options =>
        {
            options.CreateSchemaReferenceId = OpenApi.SchemaReferenceIds.Create;
            options.AddSchemaTransformer<OpenApi.ClientSchemaTransformer>();
        });

        AddAuthentication(services, configuration);
        AddApiVersioning(services);
        AddRateLimiting(services);
        AddHealth(services);
    }

    private static void AddRateLimiting(IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(SearchRateLimitPolicy, httpContext =>
            {
                var partitionKey =
                    httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anonymous";

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });
            });
        });
    }

    private static void AddHealth(IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database")
            .AddCheck<AttachmentStorageHealthCheck>("attachment-storage")
            .AddCheck<CollaboraHealthCheck>("collabora");
    }

    private static void AddAuthentication(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IClaimsTransformation, PersonClaimsTransformation>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                var jwt = configuration.GetSection("JwtBearerSettings");

                options.Authority = jwt.GetValue<string>("Authority") ?? string.Empty;
                options.Audience = jwt.GetValue<string>("Audience") ?? string.Empty;
                options.MetadataAddress = jwt.GetValue<string>("MetadataAddress") ?? string.Empty;
                options.RequireHttpsMetadata = jwt.GetValue("RequireHttpsMetadata", true);

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.GetValue<string>("ValidIssuer") ?? string.Empty,
                    ValidateAudience = true,
                    ValidAudience = jwt.GetValue<string>("ValidAudience") ?? string.Empty,
                    ValidateLifetime = true
                };
            });
    }

    private static void AddApiVersioning(IServiceCollection services)
    {
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });
    }
}
