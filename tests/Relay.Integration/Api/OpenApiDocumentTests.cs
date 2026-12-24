using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Api;

/// <summary>
/// The client's types are generated from <c>src/Relay.Web/ClientApp/openapi/v1.json</c>, so that file has to be
/// what the API serves. On a mismatch the served document goes to <c>artifacts/openapi/v1.json</c> (CI uploads
/// it); <c>RELAY_UPDATE_OPENAPI=1</c> writes it over the committed one instead. Then run
/// <c>npm run gen:api</c> in ClientApp.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public sealed class OpenApiDocumentTests(DatabaseFixture fixture)
{
    private static readonly JsonSerializerOptions Pretty = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [Fact]
    public async Task The_committed_document_is_what_the_API_serves()
    {
        var ct = TestContext.Current.CancellationToken;
        var served = Normalize(await ServedAsync(ct));

        var committedPath = Path.Combine(RepoRoot(), "src", "Relay.Web", "ClientApp", "openapi", "v1.json");
        if (Environment.GetEnvironmentVariable("RELAY_UPDATE_OPENAPI") == "1")
        {
            await File.WriteAllTextAsync(committedPath, served, ct);
            return;
        }

        var committed = File.Exists(committedPath) ? (await File.ReadAllTextAsync(committedPath, ct)).ReplaceLineEndings("\n") : "";
        if (committed != served)
        {
            var actualPath = Path.Combine(RepoRoot(), "artifacts", "openapi", "v1.json");
            Directory.CreateDirectory(Path.GetDirectoryName(actualPath)!);
            await File.WriteAllTextAsync(actualPath, served, ct);
        }

        committed.ShouldBe(served,
            "openapi/v1.json is out of date. Run this test with RELAY_UPDATE_OPENAPI=1 (or take artifacts/openapi/v1.json), then npm run gen:api.");
    }

    [Fact]
    public async Task Schemas_describe_the_wire_format()
    {
        var ct = TestContext.Current.CancellationToken;
        var schemas = JsonNode.Parse(await ServedAsync(ct))!["components"]!["schemas"]!.AsObject();

        // ReviewAssignmentRequest.id is an int: no "string" alternative, no pattern.
        var id = schemas["ReviewAssignmentRequest"]!["properties"]!["id"]!;
        id["type"]!.ToJsonString().ShouldBe("\"integer\"");
        id["pattern"].ShouldBeNull();

        var state = schemas["AssignmentState"]!;
        state["enum"]!.AsArray().Select(v => v!.GetValue<long>()).ShouldBe([0L, 1L, 2L, 3L, 4L]);
        state["x-enum-varnames"]!.AsArray().Select(v => v!.GetValue<string>()).ShouldBe(["Ongoing", "Completed", "Canceled", "InReview", "Overdue"]);

        // A reference the caller may not see is only id and visible: the rest is left out, not null.
        schemas["AssignmentRefResponse"]!["x-omitted-when-empty"]!.AsArray().Select(v => v!.GetValue<string>())
            .ShouldBe(["canceledByAncestor", "code", "dateOfExpectedCompletion", "name", "parent", "solvers", "state"]);
        schemas["AssignmentDetail"]!["x-omitted-when-empty"].ShouldBeNull();

        // FieldChange<int> and FieldChange<int?> are two schemas: a category can be cleared, a percentage can't.
        schemas["FieldChangeOfint"]!["properties"]!["to"]!["type"]!.ToJsonString().ShouldBe("\"integer\"");
        schemas["FieldChangeOfintOrNull"]!["properties"]!["to"]!["type"]!.ToJsonString().ShouldBe("[\"null\",\"integer\"]");
    }

    private async Task<string> ServedAsync(CancellationToken ct)
    {
        await using var factory = new ApiFactory(await CreateDatabaseAsync(ct));
        using var client = factory.CreateClient();
        return await client.GetStringAsync("/openapi/v1.json", ct);
    }

    /// <summary>Stable text: no server list (it names the test host), two-space indent, LF and a final newline.</summary>
    private static string Normalize(string json)
    {
        var node = JsonNode.Parse(json)!.AsObject();
        node.Remove("servers");
        return node.ToJsonString(Pretty).ReplaceLineEndings("\n") + "\n";
    }

    /// <summary>Its own database: the API's Hangfire storage installs its schema there.</summary>
    private async Task<string> CreateDatabaseAsync(CancellationToken ct)
    {
        var name = "OpenApi_" + Guid.NewGuid().ToString("N")[..12];
        await using var master = new SqlConnection(fixture.ConnectionString);
        await master.OpenAsync(ct);
        await using var create = new SqlCommand($"CREATE DATABASE [{name}]", master);
        await create.ExecuteNonQueryAsync(ct);
        return new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = name }.ConnectionString;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Relay.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Relay.sln not found above the test output.");
    }

    /// <summary>The API in Development (the only environment that maps /openapi), with no background work.</summary>
    private sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Development);
            builder.UseSetting("ConnectionStrings:relaydb", connectionString);
            builder.UseSetting("Database:MigrateOnStartup", "false");
            builder.UseSetting("Database:SeedDemoData", "false");
            builder.ConfigureTestServices(services => services.RemoveAll<IHostedService>());
        }
    }
}
