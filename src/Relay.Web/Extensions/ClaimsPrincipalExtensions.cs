using System.Security.Claims;

namespace Relay.Web.Extensions;

public static class ClaimsPrincipalExtensions
{
    // The person's id is the token's subject. The OIDC handler maps "sub" to NameIdentifier.
    public static string GetGuid(this ClaimsPrincipal? principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var claim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value
                    ?? throw new InvalidOperationException("The subject claim is missing.");

        return Guid.TryParse(claim, out var guid)
            ? guid.ToString()
            : throw new InvalidOperationException("The subject claim is not a GUID.");
    }

    extension(ClaimsPrincipal principal)
    {
        public bool IsSuperAdmin() => principal.HasClaim(ClaimTypes.Role, "SuperAdministrator");

        public string GetSub()
        {
            var sub = principal.FindFirst(ClaimTypes.NameIdentifier);

            return sub == null ? throw new InvalidOperationException($"Cannot find {ClaimTypes.NameIdentifier} claim") : sub.Value;
        }
    }
}
