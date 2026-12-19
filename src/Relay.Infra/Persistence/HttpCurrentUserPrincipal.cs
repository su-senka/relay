using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Relay.Core.Common.Security;

namespace Relay.Infra.Persistence;

public sealed class HttpCurrentUserPrincipal(IHttpContextAccessor httpContextAccessor) : ICurrentUserPrincipal
{
    public ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;
}
