namespace Relay.Core.Contracts.Manual;

/// <summary>The uploaded user manual (Manual): its size and when it was last replaced.</summary>
public sealed record ManualInfo(long Length, DateTime UploadedUtc);

/// <summary>
/// The app's one user manual, a PDF a super-admin uploads in Admin → Manual. A new upload
/// replaces the old one; no history is kept. Every signed-in user can read it.
/// </summary>
public interface IManualStore
{
    /// <summary>The largest PDF accepted.</summary>
    const long MaxBytes = 50L * 1024 * 1024;

    /// <summary>Null when no manual has been uploaded.</summary>
    ManualInfo? GetInfo();

    /// <summary>A read stream the caller disposes; null when no manual has been uploaded.</summary>
    Stream? OpenRead();

    /// <summary>Writes the new manual next to the old one, then swaps it in, so a reader never sees half a file.</summary>
    Task SaveAsync(Stream content, CancellationToken cancellationToken = default);

    /// <summary>Removes the manual; a no-op when there is none.</summary>
    void Delete();

    /// <summary>Whether the bytes start like a PDF (<c>%PDF-</c>, possibly after a little leading junk).</summary>
    static bool LooksLikePdf(ReadOnlySpan<byte> head)
    {
        // The PDF spec lets readers accept the header anywhere in the first 1024 bytes.
        var window = head.Length > 1024 ? head[..1024] : head;
        return window.IndexOf("%PDF-"u8) >= 0;
    }
}
