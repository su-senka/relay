namespace Relay.Core.Contracts.FileStorage;

public interface IFileStorageService
{
    Task<string> SaveFileAsync(string folder, string fileName, Stream content, int? assignmentId = null,
        CancellationToken cancellationToken = default);

    /// <summary>The whole file in memory. Prefer <see cref="OpenReadAsync"/> for anything that is sent to a client.</summary>
    Task<byte[]> GetFileAsync(string storageIdentifier, CancellationToken cancellationToken = default);

    /// <summary>A read stream the caller disposes (the response does, when it is returned as a file result).</summary>
    Task<Stream> OpenReadAsync(string storageIdentifier, CancellationToken cancellationToken = default);

    /// <summary>Size and last-write time without reading the content; both change when the file is replaced.</summary>
    Task<(long Length, DateTime LastWriteUtc)> GetInfoAsync(string storageIdentifier, CancellationToken cancellationToken = default);

    Task ReplaceFileAsync(string storageIdentifier, Stream content, CancellationToken cancellationToken = default);

    Task DeleteFileAsync(string storageIdentifier, CancellationToken cancellationToken = default);
}
