using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Wopi;

public interface IWopiLockDbContext
{
    DbSet<WopiLock> WopiLocks { get; }
    ChangeTracker ChangeTracker { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
