namespace Relay.Core.Features.Attachments;

public static class AttachmentUploadOptions
{
    public const long AttachmentMaxSizeBytes = 50L * 1024 * 1024;

    public static long ToDisplayMegabytes(long bytes) => (long)Math.Ceiling(bytes / 1024d / 1024d);
}
