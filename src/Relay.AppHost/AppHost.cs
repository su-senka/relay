// Local stack: SQL Server, Keycloak, Mailpit and Collabora in containers; the API, the BFF and the
// Vite dev server run on the host. The browser only ever talks to the BFF at https://localhost:7205.

var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sql")
    .WithDataVolume("relay-sql-data")
    .WithLifetime(ContainerLifetime.Persistent);

var database = sql.AddDatabase("relaydb");

// A fixed port keeps the token issuer (http://localhost:8080/realms/relay) identical for the
// browser and the API, and matches appsettings.Development.json.
var keycloak = builder.AddKeycloak("keycloak", port: 8080)
    .WithRealmImport("./Realms")
    .WithLifetime(ContainerLifetime.Persistent);

var mailpit = builder.AddContainer("mailpit", "axllent/mailpit", "v1.27")
    .WithHttpEndpoint(port: 8025, targetPort: 8025, name: "http")
    .WithEndpoint(port: 1025, targetPort: 1025, name: "smtp", scheme: "tcp");

// Collabora fetches documents back from the API over WOPI, so it needs the API's host address.
var collabora = builder.AddContainer("collabora", "collabora/code", "26.04.2.1.1")
    .WithHttpEndpoint(port: 9980, targetPort: 9980, name: "http")
    .WithEnvironment("aliasgroup1", "http://host.docker.internal:5195")
    .WithEnvironment("server_name", "localhost:9980")
    .WithEnvironment("extra_params",
        "--o:ssl.enable=false --o:ssl.termination=false " +
        "--o:net.frame_ancestors=https://localhost:7205 --o:admin_console.enable=false")
    .WithContainerRuntimeArgs("--cap-add", "MKNOD");

var api = builder.AddDotnetProject("api", "../Relay.Api")
    .WithReference(database)
    .WaitFor(database)
    .WaitFor(keycloak)
    .WaitFor(mailpit)
    .WithEnvironment("Wopi__CollaboraBaseUrl", collabora.GetEndpoint("http"))
    .WithHttpHealthCheck("/health");

var client = builder.AddViteApp("client", "../Relay.Web/ClientApp");

builder.AddDotnetProject("web", "../Relay.Web")
    .WithReference(api)
    .WaitFor(api)
    .WaitFor(client)
    .WithEnvironment("ReverseProxy__Clusters__api__Destinations__primary__Address", api.GetEndpoint("https"))
    .WithEnvironment("ReverseProxy__Clusters__client__Destinations__primary__Address", client.GetEndpoint("http"))
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

builder.Build().Run();
