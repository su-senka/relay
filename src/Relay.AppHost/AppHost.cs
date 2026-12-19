// Local stack: SQL Server, Keycloak, Mailpit and (optionally) Collabora in containers; the API, the
// BFF and the Vite dev server run as processes. The browser only ever talks to the BFF and, for the
// sign-in page, to Keycloak. In a GitHub Codespace both are reached through forwarded ports.

var builder = DistributedApplication.CreateBuilder(args);

var urls = PublicUrls.Detect();

// Collabora needs ~2 GB and a reachable WOPI host; it is off in a codespace unless asked for.
var collaboraEnabled = bool.TryParse(builder.Configuration["Relay:Collabora"], out var collabora)
    ? collabora
    : !urls.IsCodespace;

var sql = builder.AddSqlServer("sql")
    .WithDataVolume("relay-sql-data")
    .WithLifetime(ContainerLifetime.Persistent);

var database = sql.AddDatabase("relaydb");

// A fixed port keeps the backchannel address (http://localhost:8080) stable for the API and the BFF.
// KC_HOSTNAME pins the issuer to the address the browser uses; backchannel-dynamic lets the services
// keep calling Keycloak on localhost under that same issuer.
#pragma warning disable ASPIRECERTIFICATES001 // WithoutHttpsCertificate is experimental in Aspire 17
var keycloak = builder.AddKeycloak("keycloak", port: 8080)
    // Plain HTTP: Aspire would otherwise hand Keycloak the dev certificate, which isn't trusted in a
    // codespace (Linux) and would change the issuer scheme. The codespace forwarder adds TLS in front.
    .WithoutHttpsCertificate()
    .WithRealmImport("./Realms")
    .WithEnvironment("RELAY_WEB_URL", urls.Web)
    .WithEnvironment("KC_HOSTNAME", urls.Keycloak)
    .WithEnvironment("KC_HOSTNAME_BACKCHANNEL_DYNAMIC", "true")
    .WithLifetime(ContainerLifetime.Persistent);
#pragma warning restore ASPIRECERTIFICATES001

if (urls.IsCodespace)
    keycloak.WithEnvironment("KC_PROXY_HEADERS", "xforwarded");

var mailpit = builder.AddContainer("mailpit", "axllent/mailpit", "v1.27")
    .WithHttpEndpoint(port: 8025, targetPort: 8025, name: "http")
    .WithEndpoint(port: 1025, targetPort: 1025, name: "smtp", scheme: "tcp");

var api = builder.AddDotnetProject("api", "../Relay.Api")
    .WithReference(database)
    .WaitFor(database)
    .WaitFor(keycloak)
    .WaitFor(mailpit)
    .WithEnvironment("JwtBearerSettings__ValidIssuer", $"{urls.Keycloak}/realms/relay")
    .WithEnvironment("ApplicationAddress", urls.Web)
    .WithEnvironment("EmailNotifications__BaseUrl", urls.Web)
    .WithEnvironment("Wopi__FrontendOrigin", urls.Web)
    .WithHttpHealthCheck("/health", endpointName: "http");

if (collaboraEnabled)
{
    // Collabora fetches documents back from the API over WOPI, so it needs the API's host address.
    var collaboraContainer = builder.AddContainer("collabora", "collabora/code", "26.04.2.1.1")
        .WithHttpEndpoint(port: 9980, targetPort: 9980, name: "http")
        .WithEnvironment("aliasgroup1", "http://host.docker.internal:5195")
        .WithEnvironment("server_name", "localhost:9980")
        .WithEnvironment("extra_params",
            "--o:ssl.enable=false --o:ssl.termination=false " +
            $"--o:net.frame_ancestors={urls.Web} --o:admin_console.enable=false")
        .WithContainerRuntimeArgs("--cap-add", "MKNOD", "--add-host", "host.docker.internal:host-gateway");

    api.WithEnvironment("Wopi__CollaboraBaseUrl", collaboraContainer.GetEndpoint("http"));
}
else
{
    api.WithEnvironment("Wopi__CollaboraBaseUrl", string.Empty);
}

var client = builder.AddViteApp("client", "../Relay.Web/ClientApp");

builder.AddDotnetProject("web", "../Relay.Web")
    .WithReference(api)
    .WaitFor(api)
    .WaitFor(client)
    .WithEnvironment("ReverseProxy__Clusters__api__Destinations__primary__Address", api.GetEndpoint("https"))
    .WithEnvironment("ReverseProxy__Clusters__client__Destinations__primary__Address", client.GetEndpoint("http"))
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithExternalHttpEndpoints();

builder.Build().Run();

// Where the browser reaches the app and Keycloak. In a codespace that's the forwarded-port domain,
// https://<codespace>-<port>.<domain>; the BFF is forwarded on its HTTP port and the forwarder
// terminates TLS.
internal sealed record PublicUrls(string Web, string Keycloak, bool IsCodespace)
{
    public static PublicUrls Detect()
    {
        var codespace = Environment.GetEnvironmentVariable("CODESPACE_NAME");
        var domain = Environment.GetEnvironmentVariable("GITHUB_CODESPACES_PORT_FORWARDING_DOMAIN");

        if (string.IsNullOrEmpty(codespace) || string.IsNullOrEmpty(domain))
            return new("https://localhost:7205", "http://localhost:8080", IsCodespace: false);

        return new($"https://{codespace}-5205.{domain}", $"https://{codespace}-8080.{domain}", IsCodespace: true);
    }
}
