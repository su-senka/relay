using System.Text.Json.Serialization;

namespace Relay.Core.Features.Sections.Models;

public class DepartmentSectionBo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("departmentId")]
    public int DepartmentId { get; set; }
}
