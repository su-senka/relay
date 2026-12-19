using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Relay.Core.Extensions;
using Relay.Core.Features.Auditing;

namespace Relay.Infra.Persistence;

public sealed class HttpCurrentUserAccessor(IHttpContextAccessor httpContextAccessor) : ICurrentUserAccessor
{
    public Guid? UserId
    {
        get
        {
            var principal = httpContextAccessor.HttpContext?.User;

            if (principal.TryGetGuid(out var windowsUserGuid))
                return windowsUserGuid;

            var raw = principal?.FindFirstValue("oid")
                      ?? principal?.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }
}
