using System.Text.Json.Serialization;

namespace Relay.Core.Features.Tags.Models;

public class TagBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}
