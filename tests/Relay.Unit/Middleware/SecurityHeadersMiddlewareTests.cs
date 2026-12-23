using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Shouldly;
using Relay.Web.Middleware;

namespace Relay.Unit.Middleware;

public sealed class SecurityHeadersMiddlewareTests
{
    private const string Collabora = "https://office.relay.example.com";

    private static async Task<IHeaderDictionary> Run(string path, string contentType)
    {
        var mw = new SecurityHeadersMiddleware(ctx =>
        {
            ctx.Response.ContentType = contentType;
            return ctx.Response.WriteAsync("x");
        }, Collabora);
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        var feature = new TestResponseFeature();
        ctx.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpResponseFeature>(feature);
        await mw.InvokeAsync(ctx);
        await feature.FireStartingAsync();
        return ctx.Response.Headers;
    }

    private sealed class TestResponseFeature : Microsoft.AspNetCore.Http.Features.IHttpResponseFeature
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

    [Fact]
    public async Task SpaHtml_GetsPolicyNosniffAndReferrerPolicy()
    {
        var h = await Run("/", "text/html");

        h["X-Content-Type-Options"].ToString().ShouldBe("nosniff");
        h["Referrer-Policy"].ToString().ShouldBe("same-origin");
        var csp = h["Content-Security-Policy"].ToString();
        csp.ShouldContain("script-src 'self';");
        csp.ShouldContain($"frame-src 'self' {Collabora};");
        csp.ShouldContain($"form-action 'self' {Collabora};");
        csp.ShouldContain("frame-ancestors 'none'");
        csp.ShouldContain("object-src 'none'");
    }

    [Fact]
    public async Task BffJson_GetsNosniffButNoPolicy()
    {
        var h = await Run("/bff/user", "application/json");

        h["X-Content-Type-Options"].ToString().ShouldBe("nosniff");
        h["Referrer-Policy"].ToString().ShouldBe("same-origin");
        h.ContainsKey("Content-Security-Policy").ShouldBeFalse();
    }

    [Fact]
    public async Task Hangfire_GetsOnlyFrameAncestors_EvenForHtml()
    {
        var h = await Run("/hangfire/jobs", "text/html");

        h["Content-Security-Policy"].ToString().ShouldBe("frame-ancestors 'none'");
        h["X-Content-Type-Options"].ToString().ShouldBe("nosniff");
    }

    [Fact]
    public void CollaboraOrigin_ComesFromTheKey_ElseFromTheHostVariable_ElseNone()
    {
        static IConfiguration Cfg(params (string, string)[] kv)
            => new ConfigurationBuilder().AddInMemoryCollection(kv.ToDictionary(x => x.Item1, x => (string?)x.Item2)).Build();

        SecurityHeadersMiddleware.ResolveCollaboraOrigin(Cfg(("Security:CollaboraOrigin", "http://127.0.0.1:9980/x"), ("COLLABORA_HOST", "o.example")))
            .ShouldBe("http://127.0.0.1:9980");
        SecurityHeadersMiddleware.ResolveCollaboraOrigin(Cfg(("COLLABORA_HOST", "office.relay.example.com"))).ShouldBe(Collabora);
        SecurityHeadersMiddleware.ResolveCollaboraOrigin(Cfg()).ShouldBeNull();
        SecurityHeadersMiddleware.BuildPolicy(null).ShouldContain("frame-src 'self';");
    }

    [Fact]
    public void Inline_scripts_are_allowed_only_for_the_dev_server()
    {
        SecurityHeadersMiddleware.BuildPolicy(null).ShouldContain("script-src 'self';");
        SecurityHeadersMiddleware.BuildPolicy(null, devServer: true).ShouldContain("script-src 'self' 'unsafe-inline';");
    }
}
