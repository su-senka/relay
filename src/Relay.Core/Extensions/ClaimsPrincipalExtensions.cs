using System.Security.Claims;

namespace Relay.Core.Extensions;

public static class RelayClaimTypes
{
    // Added by the API's claims transformation from the person's department in the database.
    public const string Department = "relay:department";

    public const string Subject = "sub";
}

public static class ClaimsPrincipalExtensions
{
    public const string SuperAdminRole = "SuperAdministrator";

    public static string GetGuid(this ClaimsPrincipal? principal)
    {
        if (principal is null)
            throw new MissingIdentityClaimException("No authenticated principal is available.");

        var subject = FindSubject(principal);
        if (string.IsNullOrEmpty(subject))
            throw new MissingIdentityClaimException("The caller's identity claim is missing from the token.");

        if (!Guid.TryParse(subject, out var guid))
            throw new MissingIdentityClaimException("The caller's identity claim is not a GUID.");

        return guid.ToString();
    }

    public static bool TryGetGuid(this ClaimsPrincipal? principal, out Guid guid)
    {
        guid = Guid.Empty;
        var subject = principal is null ? null : FindSubject(principal);
        return !string.IsNullOrEmpty(subject) && Guid.TryParse(subject, out guid);
    }

    private static string? FindSubject(ClaimsPrincipal principal)
        => principal.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? principal.FindFirstValue(RelayClaimTypes.Subject);

    extension(ClaimsPrincipal principal)
    {
        public bool IsSuperAdmin() => principal.HasClaim(ClaimTypes.Role, SuperAdminRole);

        public bool TryGetDepartment(out int departmentId)
        {
            departmentId = 0;
            var value = principal.FindFirstValue(RelayClaimTypes.Department);
            return !string.IsNullOrWhiteSpace(value) && int.TryParse(value, out departmentId);
        }

        public string GetSub()
        {
            var sub = principal.FindFirst(ClaimTypes.NameIdentifier) ?? principal.FindFirst(RelayClaimTypes.Subject);

            return sub == null ? throw new InvalidOperationException($"Cannot find {ClaimTypes.NameIdentifier} claim") : sub.Value;
        }
    }
}
