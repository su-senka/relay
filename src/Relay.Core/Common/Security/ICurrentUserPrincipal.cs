using System.Security.Claims;

namespace Relay.Core.Common.Security;

public interface ICurrentUserPrincipal
{
    ClaimsPrincipal? Principal { get; }
}
