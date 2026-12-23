using Microsoft.AspNetCore.HttpOverrides;
using Relay.Web.Extensions;

using IPNetwork = System.Net.IPNetwork;
using Relay.Web.Middleware;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Host.UseSerilog((context, loggerConfiguration) =>
{
    loggerConfiguration
        .WriteTo.Debug()
        .WriteTo.Console()
        .ReadFrom.Configuration(context.Configuration);
}, writeToProviders: true);

builder.Services.AddPresentation(builder.Configuration);

var app = builder.Build();

var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    // Host too: behind a forwarder (a codespace port, a reverse proxy) the OIDC redirect URI has to be
    // built from the public address. Only trusted proxies are honoured, loopback by default.
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
};
foreach (var cidr in builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
{
    forwardedHeadersOptions.KnownIPNetworks.Add(IPNetwork.Parse(cidr));
}
app.UseForwardedHeaders(forwardedHeadersOptions);

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// index.html names the build's scripts, so the browser asks for it every time (an ETag keeps that
// cheap). Without a Cache-Control it guessed a lifetime from the file's age and, after an update,
// kept running the previous build until Ctrl+F5. The files under /assets carry a hash of their
// content in their name: a new build gives new names, so they never go stale.
var staticFiles = new StaticFileOptions
{
    OnPrepareResponse = context =>
        context.Context.Response.Headers.CacheControl = context.Context.Request.Path.StartsWithSegments("/assets")
            ? "public, max-age=31536000, immutable"
            : "no-cache",
};

app.UseSerilogRequestLogging();
// Never null: UseMiddleware can't bind a null argument to the constructor, and the app wouldn't start
// with Collabora off.
app.UseMiddleware<SecurityHeadersMiddleware>(
    SecurityHeadersMiddleware.ResolveCollaboraOrigin(app.Configuration) ?? string.Empty, app.Environment.IsDevelopment());
app.UseDefaultFiles();
app.UseStaticFiles(staticFiles);
app.UseMiddleware<CsrfHeaderMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapBffEndpoints();
app.MapDefaultEndpoints();
app.MapReverseProxy();

app.MapFallbackToFile("index.html", staticFiles);

app.Run();
