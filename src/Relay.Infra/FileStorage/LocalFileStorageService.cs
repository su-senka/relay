using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.FileStorage;
using Relay.Infra.FileStorage.Configuration;

namespace Relay.Infra.FileStorage;

public class LocalFileStorageService(IOptions<FileStorageOptions> options, ILogger<LocalFileStorageService> logger)
    : IFileStorageService, IFileStorageInventory
{
    private readonly string _root = Path.GetFullPath(options.Value.Root);

    public async Task<string> SaveFileAsync(string folder, string fileName, Stream content, int? assignmentId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folder))
            throw new ArgumentException("Folder must be provided.", nameof(folder));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name must be provided.", nameof(fileName));

        if (fileName.Contains('/') || fileName.Contains('\\'))
            throw new ArgumentException("File name must be a leaf name without path separators.", nameof(fileName));

        var storageIdentifier = $"{folder.Trim('/')}/{fileName}";
        var fullPath = ResolveWithinRoot(storageIdentifier);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await WriteAtomicallyAsync(fullPath, content, cancellationToken);

        logger.LogInformation("Saved file to local storage at {StorageIdentifier}", storageIdentifier);
        return storageIdentifier;
    }

    public async Task<byte[]> GetFileAsync(string storageIdentifier, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveWithinRoot(storageIdentifier);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Local storage has no file '{storageIdentifier}'.");

        return await File.ReadAllBytesAsync(fullPath, cancellationToken);
    }

    public Task<Stream> OpenReadAsync(string storageIdentifier, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveWithinRoot(storageIdentifier);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Local storage has no file '{storageIdentifier}'.");

        // Replace is a rename over the file, so a reader never sees half of a write; Delete sharing lets it happen.
        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task<(long Length, DateTime LastWriteUtc)> GetInfoAsync(string storageIdentifier, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveWithinRoot(storageIdentifier);
        var info = new FileInfo(fullPath);

        if (!info.Exists)
            throw new FileNotFoundException($"Local storage has no file '{storageIdentifier}'.");

        return Task.FromResult((info.Length, info.LastWriteTimeUtc));
    }

    public async Task ReplaceFileAsync(string storageIdentifier, Stream content, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveWithinRoot(storageIdentifier);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Local storage has no file '{storageIdentifier}'.");

        await WriteAtomicallyAsync(fullPath, content, cancellationToken);
        logger.LogInformation("Replaced file content in local storage at {StorageIdentifier}", storageIdentifier);
    }

    public Task DeleteFileAsync(string storageIdentifier, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveWithinRoot(storageIdentifier);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
            logger.LogInformation("Deleted file from local storage: {StorageIdentifier}", storageIdentifier);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListAllFilesAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_root))
            return Task.FromResult<IReadOnlyList<string>>([]);

        var identifiers = Directory
            .EnumerateFiles(_root, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(_root, path).Replace(Path.DirectorySeparatorChar, '/'))
            // The manual shares the volume but is no attachment (Admin → Manual).
            .Where(id => !string.Equals(id, Manual.ManualStore.FileName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Task.FromResult<IReadOnlyList<string>>(identifiers);
    }

    private static async Task WriteAtomicallyAsync(string fullPath, Stream content, CancellationToken cancellationToken)
    {
        var tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var file = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await content.CopyToAsync(file, cancellationToken);
            }

            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
            throw;
        }
    }

    private string ResolveWithinRoot(string storageIdentifier)
    {
        if (string.IsNullOrWhiteSpace(storageIdentifier))
            throw new ArgumentException("Storage identifier must be provided.", nameof(storageIdentifier));

        var fullPath = Path.GetFullPath(Path.Combine(_root, storageIdentifier.TrimStart('/')));

        if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
            !string.Equals(fullPath, _root, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Storage identifier '{storageIdentifier}' escapes the storage root.");
        }

        return fullPath;
    }
}
