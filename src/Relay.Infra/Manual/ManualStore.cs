using Microsoft.Extensions.Logging;
using Relay.Core.Contracts.Manual;

namespace Relay.Infra.Manual;

/// <summary>
/// Keeps the manual as one PDF on the server, next to the attachments (FileStorage:Root), so it lives on
/// the same persistent volume and survives redeploys.
/// </summary>
public sealed class ManualStore(string path, ILogger<ManualStore> logger) : IManualStore
{
    /// <summary>The file's name inside the storage root; the attachment storage audit skips it.</summary>
    public const string FileName = "manual.pdf";

    public string Path { get; } = System.IO.Path.GetFullPath(path);

    public ManualInfo? GetInfo()
    {
        var info = new FileInfo(Path);
        return info.Exists ? new ManualInfo(info.Length, info.LastWriteTimeUtc) : null;
    }

    public Stream? OpenRead()
    {
        try
        {
            // Save is a rename over the file, so Delete sharing lets it happen while someone reads.
            return new FileStream(Path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public async Task SaveAsync(Stream content, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var tempPath = $"{Path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var file = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await content.CopyToAsync(file, cancellationToken);
            }

            File.Move(tempPath, Path, overwrite: true);
            logger.LogInformation("Saved the manual to {Path}", Path);
        }
        catch
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
            throw;
        }
    }

    public void Delete()
    {
        if (!File.Exists(Path))
            return;

        File.Delete(Path);
        logger.LogInformation("Deleted the manual at {Path}", Path);
    }
}
