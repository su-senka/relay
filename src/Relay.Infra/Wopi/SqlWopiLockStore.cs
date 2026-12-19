using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Domain.Entities;

namespace Relay.Infra.Wopi;

public class SqlWopiLockStore(IWopiLockDbContext context) : IWopiLockStore
{
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(30);

    public async Task<string?> GetLockAsync(int fileId, CancellationToken cancellationToken = default)
    {
        var row = await context.WopiLocks.AsNoTracking()
            .FirstOrDefaultAsync(x => x.AttachmentId == fileId, cancellationToken);

        return IsActive(row) ? row!.LockId : null;
    }

    public async Task<bool> TryLockAsync(int fileId, string lockId, CancellationToken cancellationToken = default)
    {
        var row = await context.WopiLocks.FirstOrDefaultAsync(x => x.AttachmentId == fileId, cancellationToken);

        if (IsActive(row) && row!.LockId != lockId)
            return false;

        if (row is null)
        {
            context.WopiLocks.Add(new WopiLock
            {
                AttachmentId = fileId,
                LockId = lockId,
                ExpiresAt = DateTimeOffset.UtcNow.Add(LockDuration),
            });
        }
        else
        {
            row.LockId = lockId;
            row.ExpiresAt = DateTimeOffset.UtcNow.Add(LockDuration);
        }

        return await TrySaveAsync(cancellationToken);
    }

    public async Task<bool> TryUnlockAsync(int fileId, string lockId, CancellationToken cancellationToken = default)
    {
        var row = await context.WopiLocks.FirstOrDefaultAsync(x => x.AttachmentId == fileId, cancellationToken);

        if (!IsActive(row) || row!.LockId != lockId)
            return false;

        context.WopiLocks.Remove(row);
        return await TrySaveAsync(cancellationToken);
    }

    public async Task<bool> TryRelockAsync(int fileId, string oldLockId, string newLockId, CancellationToken cancellationToken = default)
    {
        var row = await context.WopiLocks.FirstOrDefaultAsync(x => x.AttachmentId == fileId, cancellationToken);

        if (!IsActive(row) || row!.LockId != oldLockId)
            return false;

        row.LockId = newLockId;
        row.ExpiresAt = DateTimeOffset.UtcNow.Add(LockDuration);
        return await TrySaveAsync(cancellationToken);
    }

    private static bool IsActive(WopiLock? row) => row is not null && row.ExpiresAt > DateTimeOffset.UtcNow;

    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            foreach (var entry in context.ChangeTracker.Entries().ToList())
                entry.State = EntityState.Detached;
            return false;
        }
    }
}
