using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Relay.Core.Contracts.People;
using Relay.Core.Extensions;

namespace Relay.Api.Authentication;

// Keeps the People table in step with the identity provider and adds the department claim the
// authorization code reads. Membership lives in the app, so it can't come from the token.
public sealed class PersonClaimsTransformation(IPersonSignInSync signInSync) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true
            || principal.HasClaim(c => c.Type == RelayClaimTypes.Department)
            || !principal.TryGetGuid(out var id))
        {
            return principal;
        }

        var profile = new SignedInProfile(
            id,
            principal.FindFirstValue("name") ?? principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty,
            principal.FindFirstValue("email") ?? principal.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
            principal.FindFirstValue("preferred_username") ?? string.Empty);

        var departmentCode = await signInSync.SyncAsync(profile);
        if (departmentCode is null)
            return principal;

        var identity = new ClaimsIdentity();
        identity.AddClaim(new Claim(RelayClaimTypes.Department, departmentCode.Value.ToString()));
        principal.AddIdentity(identity);
        return principal;
    }
}
