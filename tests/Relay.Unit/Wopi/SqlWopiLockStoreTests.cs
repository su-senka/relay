using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Domain.Entities;
using Relay.Infra.Wopi;
using Shouldly;

namespace Relay.Unit.Wopi;

public class TestWopiLockDbContext(DbContextOptions<TestWopiLockDbContext> options)
    : DbContext(options), IWopiLockDbContext
{
    public DbSet<WopiLock> WopiLocks { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<WopiLock>().HasKey(x => x.AttachmentId);
}

public sealed class SqlWopiLockStoreTests : IDisposable
{
    // SQLite in memory rather than the EF in-memory provider: it is relational, so keys and
    // constraints behave like SQL Server. The database lives as long as this open connection.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SqlWopiLockStoreTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    private SqlWopiLockStore CreateStore()
    {
        var options = new DbContextOptionsBuilder<TestWopiLockDbContext>()
            .UseSqlite(_connection)
            .Options;
        var context = new TestWopiLockDbContext(options);
        context.Database.EnsureCreated();
        return new SqlWopiLockStore(context);
    }

    [Fact]
    public async Task TryLock_UnlockedFile_AcquiresLock()
    {
        var store = CreateStore();

        (await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await store.GetLockAsync(1, TestContext.Current.CancellationToken)).ShouldBe("L1");
    }

    [Fact]
    public async Task TryLock_SameLockId_RefreshesSuccessfully()
    {
        var store = CreateStore();

        (await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task TryLock_DifferentLockId_Fails()
    {
        var store = CreateStore();

        (await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await store.TryLockAsync(1, "L2", TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await store.GetLockAsync(1, TestContext.Current.CancellationToken)).ShouldBe("L1");
    }

    [Fact]
    public async Task TryUnlock_MatchingLockId_ReleasesLock()
    {
        var store = CreateStore();
        await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken);

        (await store.TryUnlockAsync(1, "L1", TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await store.GetLockAsync(1, TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task TryUnlock_WrongLockId_Fails()
    {
        var store = CreateStore();
        await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken);

        (await store.TryUnlockAsync(1, "L2", TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await store.GetLockAsync(1, TestContext.Current.CancellationToken)).ShouldBe("L1");
    }

    [Fact]
    public async Task TryRelock_MatchingOldLock_ReplacesLockId()
    {
        var store = CreateStore();
        await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken);

        (await store.TryRelockAsync(1, "L1", "L2", TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await store.GetLockAsync(1, TestContext.Current.CancellationToken)).ShouldBe("L2");
    }

    [Fact]
    public async Task TryRelock_WrongOldLock_Fails()
    {
        var store = CreateStore();
        await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken);

        (await store.TryRelockAsync(1, "L9", "L2", TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await store.GetLockAsync(1, TestContext.Current.CancellationToken)).ShouldBe("L1");
    }

    [Fact]
    public async Task Locks_AreIndependentPerFile()
    {
        var store = CreateStore();
        await store.TryLockAsync(1, "L1", TestContext.Current.CancellationToken);

        (await store.GetLockAsync(2, TestContext.Current.CancellationToken)).ShouldBeNull();
        (await store.TryLockAsync(2, "L2", TestContext.Current.CancellationToken)).ShouldBeTrue();
    }
}
