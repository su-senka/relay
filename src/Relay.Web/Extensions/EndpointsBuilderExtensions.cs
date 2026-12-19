using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace Relay.Web.Extensions;

public static class EndpointsBuilderExtensions
{
    public static void MapBffEndpoints(this WebApplication app)
    {
        app.MapGet("/bff/login", (HttpContext ctx, string? returnUrl) =>
        {
            var redirect = IsLocalUrl(returnUrl) ? returnUrl! : "/";

            return Results.Challenge(new AuthenticationProperties { RedirectUri = redirect });
        }).AllowAnonymous();

        app.MapGet("/bff/logout", async (HttpContext ctx) =>
        {
            var fetchSite = ctx.Request.Headers["Sec-Fetch-Site"].ToString();
            if (fetchSite == "cross-site")
            {
                return Results.BadRequest();
            }

            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await ctx.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme);

            return Results.Empty;
        }).RequireAuthorization();

        app.MapGet("/bff/user", (HttpContext ctx, IWebHostEnvironment env, IConfiguration config) =>
        {
            var user = ctx.User;

            if (user.Identity?.IsAuthenticated != true)
            {
                return Results.Unauthorized();
            }

            var supportUrl = config["Support:Url"];

            return Results.Ok(new
            {
                Name = user.Identity.Name
                    ?? user.FindFirst("name")?.Value
                    ?? user.FindFirst("preferred_username")?.Value,
                Id = SafeGetGuid(user),
                IsSuperAdmin = user.IsSuperAdmin(),
                Roles = user.FindAll(System.Security.Claims.ClaimTypes.Role).Select(c => c.Value),
                Claims = user.Claims.Select(c => new { c.Type, c.Value }),
                Environment = env.EnvironmentName,
                // The ticket-form link for the side navigation; null hides it.
                SupportUrl = string.IsNullOrWhiteSpace(supportUrl) ? null : supportUrl,
            });
        }).AllowAnonymous();
    }

    private static string? SafeGetGuid(System.Security.Claims.ClaimsPrincipal user)
    {
        try
        {
            return user.GetGuid();
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Control characters are rejected first: browsers strip tab/CR/LF, so "/\t/evil.example" would become "//evil.example".
    internal static bool IsLocalUrl(string? url)
        => !string.IsNullOrEmpty(url)
           && !url.Any(c => c < 0x20 || c == 0x7F)
           && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\");
}
