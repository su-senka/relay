using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Respawn;
using Respawn.Graph;
using Testcontainers.MsSql;
using Relay.Infra.Persistence.Context;

namespace Relay.Integration.Infrastructure;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private SqlConnection _respawnConnection = null!;
    private Respawner _respawner = null!;

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        await using (var context = CreateContext())
            await context.Database.MigrateAsync();

        var historyTables = await GetTemporalHistoryTablesAsync();

        _respawnConnection = new SqlConnection(ConnectionString);
        await _respawnConnection.OpenAsync();

        _respawner = await Respawner.CreateAsync(_respawnConnection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            TablesToIgnore = [.. historyTables, new Table("__EFMigrationsHistory")],
        });
    }

    private async Task<IReadOnlyList<Table>> GetTemporalHistoryTablesAsync()
    {
        const string sql = """
            SELECT s.name AS SchemaName, t.name AS TableName
            FROM sys.tables t
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            WHERE t.temporal_type = 1;
            """;

        var tables = new List<Table>();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            tables.Add(new Table(reader.GetString(0), reader.GetString(1)));

        return tables;
    }

    public async ValueTask DisposeAsync()
    {
        await _respawnConnection.DisposeAsync();
        await _container.DisposeAsync();
    }

    public RelayContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(ConnectionString, o => o.UseHierarchyId())
            .Options;
        return new RelayContext(options);
    }

    public Task ResetAsync() => _respawner.ResetAsync(_respawnConnection);
}
