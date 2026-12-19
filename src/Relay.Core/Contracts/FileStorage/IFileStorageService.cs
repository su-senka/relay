namespace Relay.Core.Contracts.FileStorage;

public interface IFileStorageService
{
    Task<string> SaveFileAsync(string folder, string fileName, Stream content, int? assignmentId = null,
        CancellationToken cancellationToken = default);

    Task<byte[]> GetFileAsync(string storageIdentifier, CancellationToken cancellationToken = default);

    Task ReplaceFileAsync(string storageIdentifier, Stream content, CancellationToken cancellationToken = default);

    Task DeleteFileAsync(string storageIdentifier, CancellationToken cancellationToken = default);
}
