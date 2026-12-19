namespace Relay.Core.Contracts.FileStorage;

public interface IFileStorageInventory
{
    Task<IReadOnlyList<string>> ListAllFilesAsync(CancellationToken cancellationToken = default);
}
