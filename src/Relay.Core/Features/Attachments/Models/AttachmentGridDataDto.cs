using System.Text.Json.Serialization;

namespace Relay.Core.Features.Attachments.Models;

public class AttachmentGridDataDto
{
    [JsonPropertyName("items")]
    public IEnumerable<AttachmentBo> Items { get; set; } = [];

    [JsonPropertyName("total")]
    public int Total { get; set; }
}
