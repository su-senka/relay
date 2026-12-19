using System.Net.Http.Headers;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Relay.Web.Auth;
using Yarp.ReverseProxy.Transforms;

namespace Relay.Web.Extensions;

public static class ServiceCollectionExtensions
{
    public static void AddPresentation(this IServiceCollection services, ConfigurationManager configuration)
    {
        AddAuthentication(services, configuration);
        AddAuthorization(services);
        AddApiProxy(services, configuration);
        AddApiRateLimiter(services, configuration);
    }

    /// <summary>The YARP routes <c>api</c>, <c>api-attachment-upload</c> and <c>api-manual-upload</c> name this policy.</summary>
    public const string ApiRateLimitPolicy = "api";

    /// <summary>
    /// A generous per-person ceiling on /api: a backstop against a runaway client or a stolen cookie, not a
    /// throttle for normal use. Hangfire is not under it; its dashboard polls.
    /// </summary>
    private static void AddApiRateLimiter(IServiceCollection services, ConfigurationManager configuration)
    {
        var permits = configuration.GetValue("RateLimiting:ApiPermitsPerMinute", 600);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new { error = "Too many requests, try again in a moment." }, cancellationToken);
            };

            options.AddPolicy(ApiRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(ApiRateLimitKey(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permits,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });
    }

    /// <summary>The person (same claim order as the API's own limiter), else the caller's address.</summary>
    internal static string ApiRateLimitKey(HttpContext httpContext)
        => httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? httpContext.User.FindFirstValue("sub")
           ?? httpContext.Connection.RemoteIpAddress?.ToString()
           ?? "anonymous";

    private static void AddAuthentication(IServiceCollection services, ConfigurationManager configuration)
    {
        var oidcSettings = configuration.GetSection(OidcSettings.SectionName).Get<OidcSettings>()
            ?? throw new InvalidOperationException($"Missing '{OidcSettings.SectionName}' configuration.");

        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
                options.DefaultSignOutScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.Cookie.Name = "Relay.Auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

                options.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(options =>
            {
                options.MetadataAddress = oidcSettings.MetadataAddress;
                options.RequireHttpsMetadata = oidcSettings.RequireHttpsMetadata;
                options.ClientId = oidcSettings.ClientId;
                options.ClientSecret = oidcSettings.ClientSecret;
                options.ResponseType = OpenIdConnectResponseType.Code;

                options.ResponseMode = OpenIdConnectResponseMode.Query;
                options.NonceCookie.SameSite = SameSiteMode.Lax;
                options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.SignOutScheme = OpenIdConnectDefaults.AuthenticationScheme;
                options.SignedOutRedirectUri = "/";

                options.Scope.Clear();
                foreach (var scope in oidcSettings.Scopes)
                {
                    options.Scope.Add(scope);
                }

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = ClaimTypes.Name,
                    RoleClaimType = ClaimTypes.Role
                };

            });

        services.ConfigureCookieOidcRefresh(
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme);

        services.AddSingleton<IClaimsTransformation, MappedClaimsTransformation>();
    }

    private static void ConfigureCookieOidcRefresh(this IServiceCollection services, string cookieScheme, string oidcScheme)
    {
        services.AddSingleton<CookieOidcRefresher>();

        services.AddOptions<CookieAuthenticationOptions>(cookieScheme)
            .Configure<CookieOidcRefresher>((cookieOptions, refresher) =>
            {
                cookieOptions.Events.OnValidatePrincipal =
                    context => refresher.ValidateOrRefreshCookieAsync(context, oidcScheme);
            });

        services.AddOptions<OpenIdConnectOptions>(oidcScheme).Configure(oidcOptions =>
        {
            oidcOptions.Scope.Add(OpenIdConnectScope.OfflineAccess);
            oidcOptions.SaveTokens = true;
        });
    }

    private static void AddAuthorization(IServiceCollection services)
        => services.AddAuthorization(options =>
        {
            options.AddPolicy(PolicyNames.ApiProxy, policy => policy
                .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());
        });

    private static void AddApiProxy(IServiceCollection services, ConfigurationManager configuration)
    {
        services
            .AddReverseProxy()
            .LoadFromConfig(configuration.GetSection("ReverseProxy"))
            .AddTransforms(builderContext =>
            {
                builderContext.AddRequestTransform(async transformContext =>
                {
                    var accessToken = await transformContext.HttpContext.GetTokenAsync("access_token");

                    if (!string.IsNullOrEmpty(accessToken))
                    {
                        transformContext.ProxyRequest.Headers.Authorization =
                            new AuthenticationHeaderValue("Bearer", accessToken);
                    }
                });
            });
    }

}
