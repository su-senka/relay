using Relay.Infra.Persistence.Context;

namespace Relay.Integration.Infrastructure;

[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "integration-database";
}

[Collection(IntegrationTestCollection.Name)]
public abstract class IntegrationTestBase(DatabaseFixture fixture) : IAsyncLifetime
{
    protected DatabaseFixture Fixture { get; } = fixture;

    protected RelayContext CreateContext() => Fixture.CreateContext();

    public virtual async ValueTask InitializeAsync() => await Fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
