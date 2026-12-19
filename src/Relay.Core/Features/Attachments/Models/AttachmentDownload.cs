namespace Relay.Core.Features.Attachments.Models;

public class AttachmentDownload
{
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Opened for reading; the response disposes it once it is sent.</summary>
    public Stream Content { get; set; } = Stream.Null;

    public string DownloadName { get; set; } = string.Empty;
}
