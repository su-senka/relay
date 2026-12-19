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

app.UseSerilogRequestLogging();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseMiddleware<CsrfHeaderMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapBffEndpoints();
app.MapDefaultEndpoints();
app.MapReverseProxy();

app.MapFallbackToFile("index.html");

app.Run();
