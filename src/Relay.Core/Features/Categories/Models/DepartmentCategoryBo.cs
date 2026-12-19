using System.Text.Json.Serialization;

namespace Relay.Core.Features.Categories.Models;

public class DepartmentCategoryBo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("departmentId")]
    public int DepartmentId { get; set; }
}
