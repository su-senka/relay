using Microsoft.AspNetCore.Http;
using Shouldly;
using Relay.Web.Middleware;

namespace Relay.Unit.Middleware;

public sealed class CsrfHeaderMiddlewareTests
{
    private static async Task<(int Status, bool NextCalled)> Run(string method, string path, string? fetchSite = null, string? origin = null, bool csrf = false)
    {
        var called = false;
        var mw = new CsrfHeaderMiddleware(_ => { called = true; return Task.CompletedTask; });
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        ctx.Request.Scheme = "https";
        ctx.Request.Host = new HostString("tt.example");
        if (fetchSite is not null) ctx.Request.Headers["Sec-Fetch-Site"] = fetchSite;
        if (origin is not null) ctx.Request.Headers.Origin = origin;
        if (csrf) ctx.Request.Headers[CsrfHeaderMiddleware.HeaderName] = "1";
        await mw.InvokeAsync(ctx);
        return (ctx.Response.StatusCode, called);
    }

    [Fact]
    public async Task HangfirePost_SameSite_Forbidden()
        => (await Run("POST", "/hangfire/jobs/x", fetchSite: "same-site")).ShouldBe((403, false));

    [Fact]
    public async Task HangfirePost_SameOrigin_Passes()
        => (await Run("POST", "/hangfire/jobs/x", fetchSite: "same-origin")).NextCalled.ShouldBeTrue();

    [Fact]
    public async Task HangfirePost_NoFetchSite_MatchingOrigin_Passes()
        => (await Run("POST", "/hangfire/jobs/x", origin: "https://tt.example")).NextCalled.ShouldBeTrue();

    [Fact]
    public async Task HangfirePost_NoFetchSite_OtherOrigin_Forbidden()
        => (await Run("POST", "/hangfire/jobs/x", origin: "https://evil.example.com")).ShouldBe((403, false));

    [Fact]
    public async Task HangfirePost_NoFetchSite_NoOrigin_Forbidden()
        => (await Run("POST", "/hangfire/jobs/x")).ShouldBe((403, false));

    [Fact]
    public async Task HangfireGet_Passes()
        => (await Run("GET", "/hangfire/jobs", fetchSite: "same-site")).NextCalled.ShouldBeTrue();

    [Fact]
    public async Task ApiWithoutCsrfHeader_Is400()
        => (await Run("POST", "/api/v1/x")).ShouldBe((400, false));

    [Fact]
    public async Task ApiWithCsrfHeader_Passes()
        => (await Run("POST", "/api/v1/x", csrf: true)).NextCalled.ShouldBeTrue();
}
