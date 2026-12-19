namespace Relay.Core.Features.Attachments.Models;

public class AttachmentDownload
{
    public string ContentType { get; set; } = string.Empty;

    public byte[] FileBytes { get; set; } = [];

    public string DownloadName { get; set; } = string.Empty;
}
