using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace Relay.Web.Auth;

public sealed class MappedClaimsTransformation(IConfiguration configuration) : IClaimsTransformation
{
    public const string SectionName = "Authentication:ClaimMappings";

    private readonly Dictionary<string, string> _mappings =
        configuration.GetSection(SectionName).Get<Dictionary<string, string>>() ?? [];

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (_mappings.Count == 0 || principal.Identity is not ClaimsIdentity identity)
        {
            return Task.FromResult(principal);
        }

        foreach (var (source, target) in _mappings)
        {
            if (principal.HasClaim(c => c.Type == target))
            {
                continue;
            }

            foreach (var claim in principal.FindAll(source).ToList())
            {
                identity.AddClaim(new Claim(target, claim.Value, claim.ValueType, claim.Issuer));
            }
        }

        return Task.FromResult(principal);
    }
}
