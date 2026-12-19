namespace Relay.Core.Features.Attachments;

public sealed class AttachmentUploadOptions
{
    // Not configurable on purpose; change it here.
    public const long DefaultAttachmentMaxSizeBytes = 50L * 1024 * 1024;

    /// <summary>
    /// Request body limit of the upload endpoint (API and BFF route): the file plus room for the multipart
    /// framing and the metadata field. Kestrel's default is 30 000 000 bytes.
    /// </summary>
    public const long MaxUploadRequestBytes = DefaultAttachmentMaxSizeBytes + 1024 * 1024;

    // Not configurable on purpose; change it here.
    public static long AttachmentMaxSizeBytes => DefaultAttachmentMaxSizeBytes;

    public static long ToDisplayMegabytes(long bytes) => (long)Math.Ceiling(bytes / 1024d / 1024d);
}
