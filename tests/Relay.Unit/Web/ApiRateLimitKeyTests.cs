using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Shouldly;
using Relay.Web.Extensions;

namespace Relay.Unit.Web;

public sealed class ApiRateLimitKeyTests
{
    private static DefaultHttpContext Context(params Claim[] claims)
    {
        var ctx = new DefaultHttpContext();
        ctx.Connection.RemoteIpAddress = IPAddress.Parse("10.89.10.2");
        if (claims.Length > 0)
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        return ctx;
    }

    [Fact]
    public void NameIdentifier_IsTheKey()
        => ServiceCollectionExtensions.ApiRateLimitKey(Context(new Claim(ClaimTypes.NameIdentifier, "abc")))
            .ShouldBe("abc");

    [Fact]
    public void Anonymous_IsKeyedByAddress()
        => ServiceCollectionExtensions.ApiRateLimitKey(Context()).ShouldBe("10.89.10.2");
}
