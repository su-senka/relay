using System.Text.Json.Serialization;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Departments.Models;

public class DepartmentDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("code")]
    public int Code { get; set; }

    [JsonPropertyName("name")]
    public string DepartmentName { get; set; } = string.Empty;

    [JsonPropertyName("abbreviation")]
    public string Abbreviation { get; set; } = string.Empty;

    [JsonPropertyName("admins")]
    public List<PersonDto> Admins { get; set; } = [];

    [JsonPropertyName("config")]
    public ConfigBo Config { get; set; } = new();
}
