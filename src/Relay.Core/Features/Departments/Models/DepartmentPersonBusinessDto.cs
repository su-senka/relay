using System.Text.Json.Serialization;

namespace Relay.Core.Features.Departments.Models;

public class DepartmentPersonBusinessDto
{
    [JsonPropertyName("personGuid")]
    public Guid PersonGuid { get; set; }

    [JsonPropertyName("departmentId")]
    public int DepartmentId { get; set; }
}
