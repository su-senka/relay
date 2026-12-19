using System.Security.Claims;

namespace Relay.Core.Extensions;

public static class RelayClaimTypes
{
    // Added by the API from the People table (PersonClaimsTransformation): the code of the caller's
    // department. Membership is managed in the app, so it never comes from the token.
    public const string Department = "relay:department";

    public const string Subject = "sub";
}

public static class ClaimsPrincipalExtensions
{
    public const string SuperAdminRole = "SuperAdministrator";

    // The person's id is the token's subject. JwtBearer maps "sub" to NameIdentifier.
    public static string GetGuid(this ClaimsPrincipal? principal)
    {
        if (principal is null)
            throw new MissingIdentityClaimException("No authenticated principal is available.");

        var claim = SubjectOf(principal);
        if (string.IsNullOrEmpty(claim))
            throw new MissingIdentityClaimException("The caller's identity claim is missing from the token.");

        if (!Guid.TryParse(claim, out var guid))
            throw new MissingIdentityClaimException("The caller's identity claim is malformed.");

        return guid.ToString();
    }

    public static bool TryGetGuid(this ClaimsPrincipal? principal, out Guid guid)
    {
        guid = Guid.Empty;
        var claim = principal is null ? null : SubjectOf(principal);
        return !string.IsNullOrEmpty(claim) && Guid.TryParse(claim, out guid);
    }

    private static string? SubjectOf(ClaimsPrincipal principal)
        => principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst(RelayClaimTypes.Subject)?.Value;

    extension(ClaimsPrincipal principal)
    {
        public bool IsSuperAdmin() => principal.HasClaim(ClaimTypes.Role, SuperAdminRole);

        // The caller's department code, when they belong to one.
        public bool TryGetDepartment(out int departmentCode)
        {
            departmentCode = 0;
            var value = principal.FindFirst(RelayClaimTypes.Department)?.Value;
            return !string.IsNullOrWhiteSpace(value) && int.TryParse(value, out departmentCode);
        }

        public string GetSub()
        {
            var sub = principal.FindFirst(ClaimTypes.NameIdentifier);

            return sub == null ? throw new InvalidOperationException($"Cannot find {ClaimTypes.NameIdentifier} claim") : sub.Value;
        }
    }
}
