using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;
using Relay.Infra.Persistence.Context;

namespace Relay.Integration.Infrastructure;

/// <summary>
/// <c>dotnet ef migrations script --idempotent</c>, run batch by batch the way sqlcmd does, is how a
/// deployment that doesn't call <c>Migrate()</c> applies the schema. SQL Server compiles each GO batch
/// before it runs, so a statement that names a column added earlier in the same batch fails ("Invalid
/// column name"). <c>Migrate()</c> runs statement by statement and never sees that. Each test uses its own
/// database on the shared container.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public sealed class IdempotentSchemaScriptTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task The_script_applies_to_an_empty_database_and_again_to_itself()
    {
        var db = await CreateDatabaseAsync();
        var full = Script(fromMigration: null);

        await RunAsync(db, full);
        await RunAsync(db, full);

        (await LatestMigrationAsync(db)).ShouldBe(Migrations().Last());
    }

    [Fact]
    public async Task The_script_upgrades_a_database_at_the_previous_migration()
    {
        // The history was squashed into InitialCreate, so there is no older schema to upgrade yet.
        var migrations = Migrations();
        Assert.SkipWhen(migrations.Length < 2, "Only one migration: nothing to upgrade from.");
        var previous = migrations[^2];

        var db = await CreateDatabaseAsync();
        await RunAsync(db, Script(fromMigration: null, toMigration: previous));
        (await LatestMigrationAsync(db)).ShouldBe(previous);

        await RunAsync(db, Script(fromMigration: null));

        (await LatestMigrationAsync(db)).ShouldBe(Migrations().Last());
    }

    private static RelayContext DesignContext() =>
        new(new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer("Server=build.invalid;Database=Relay", o => o.UseHierarchyId())
            .Options);

    private static string[] Migrations()
    {
        using var ctx = DesignContext();
        return ctx.Database.GetMigrations().ToArray();
    }

    private static string Script(string? fromMigration, string? toMigration = null)
    {
        using var ctx = DesignContext();
        return ctx.GetService<IMigrator>().GenerateScript(fromMigration, toMigration, MigrationsSqlGenerationOptions.Idempotent);
    }

    private async Task<string> CreateDatabaseAsync()
    {
        var name = "Script_" + Guid.NewGuid().ToString("N")[..12];
        await using var master = new SqlConnection(fixture.ConnectionString);
        await master.OpenAsync(TestContext.Current.CancellationToken);
        await using var create = new SqlCommand($"CREATE DATABASE [{name}]", master);
        await create.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        return new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = name }.ConnectionString;
    }

    /// <summary>One command per GO batch, as sqlcmd sends them.</summary>
    private static async Task RunAsync(string connectionString, string script)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline))
        {
            if (string.IsNullOrWhiteSpace(batch)) continue;
            await using var command = new SqlCommand(batch, connection) { CommandTimeout = 120 };
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    private static async Task<string> LatestMigrationAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand("SELECT MAX(MigrationId) FROM __EFMigrationsHistory", connection);
        return (string)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
