using System.Security.Claims;

namespace Relay.Web.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string GetGuid(this ClaimsPrincipal? principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var subject = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
        return Guid.TryParse(subject, out var guid)
            ? guid.ToString()
            : throw new InvalidOperationException("The signed-in user has no GUID subject claim.");
    }

    extension(ClaimsPrincipal principal)
    {
        public bool IsSuperAdmin() => principal.HasClaim(ClaimTypes.Role, "SuperAdministrator");

        public string GetSub()
        {
            var sub = principal.FindFirst(ClaimTypes.NameIdentifier) ?? principal.FindFirst("sub");

            return sub == null ? throw new InvalidOperationException($"Cannot find {ClaimTypes.NameIdentifier} claim") : sub.Value;
        }
    }
}
