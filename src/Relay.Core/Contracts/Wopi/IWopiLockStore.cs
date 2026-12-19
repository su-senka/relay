namespace Relay.Core.Contracts.Wopi;

public interface IWopiLockStore
{
    Task<string?> GetLockAsync(int fileId, CancellationToken cancellationToken = default);

    Task<bool> TryLockAsync(int fileId, string lockId, CancellationToken cancellationToken = default);

    Task<bool> TryUnlockAsync(int fileId, string lockId, CancellationToken cancellationToken = default);

    Task<bool> TryRelockAsync(int fileId, string oldLockId, string newLockId, CancellationToken cancellationToken = default);
}
