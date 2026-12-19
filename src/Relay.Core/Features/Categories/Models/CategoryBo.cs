using System.Text.Json.Serialization;

namespace Relay.Core.Features.Categories.Models;

public class CategoryBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("catName")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("totalAss")]
    public int TotalAssignments { get; set; }
}
