using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Relay.Web.Middleware;

namespace Relay.Unit.Middleware;

/// <summary>
/// The middleware as Program.cs registers it, through <c>UseMiddleware</c>. With Collabora off (the default in a
/// codespace) there is no origin, and the BFF has to start anyway.
/// </summary>
public sealed class SecurityHeadersMiddlewareRegistrationTests
{
    private static RequestDelegate Pipeline(params object?[] args)
    {
        var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());
        app.UseMiddleware<SecurityHeadersMiddleware>(args!);
        app.Run(ctx =>
        {
            ctx.Response.ContentType = "text/html";
            return ctx.Response.WriteAsync("x");
        });
        return app.Build();
    }

    private static async Task<string> CspOf(RequestDelegate pipeline)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/";
        var feature = new StartingResponseFeature();
        ctx.Features.Set<IHttpResponseFeature>(feature);
        await pipeline(ctx);
        await feature.FireStartingAsync();
        return ctx.Response.Headers.ContentSecurityPolicy.ToString();
    }

    [Fact]
    public async Task With_collabora_off_the_pipeline_builds_and_frames_only_self()
    {
        var origin = SecurityHeadersMiddleware.ResolveCollaboraOrigin(new ConfigurationBuilder().Build());
        origin.ShouldBeNull();

        var csp = await CspOf(Pipeline(origin ?? string.Empty, false));

        csp.ShouldBe(SecurityHeadersMiddleware.BuildPolicy(null));
        csp.ShouldContain("frame-src 'self';");
        csp.ShouldContain("form-action 'self';");
    }

    [Fact]
    public void A_null_origin_cant_be_bound_by_UseMiddleware()
    {
        // Why Program.cs passes string.Empty instead of the resolved (null) origin.
        Should.Throw<Exception>(() => Pipeline(null, false));
    }

    [Fact]
    public async Task In_development_the_registered_middleware_allows_inline_scripts()
    {
        var csp = await CspOf(Pipeline(string.Empty, true));

        csp.ShouldContain("script-src 'self' 'unsafe-inline';");
    }

    private sealed class StartingResponseFeature : IHttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _starting = [];
        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted => false;
        public void OnStarting(Func<object, Task> callback, object state) => _starting.Add((callback, state));
        public void OnCompleted(Func<object, Task> callback, object state) { }

        public async Task FireStartingAsync()
        {
            for (var i = _starting.Count - 1; i >= 0; i--)
                await _starting[i].Callback(_starting[i].State);
        }
    }
}
