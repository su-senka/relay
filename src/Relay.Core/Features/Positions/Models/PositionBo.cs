using System.Text.Json.Serialization;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;

namespace Relay.Core.Features.Positions.Models;

public class PositionBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("abbreviation")]
    public string Abbreviation { get; set; } = string.Empty;

    [JsonPropertyName("fullName")]
    public string PositionName { get; set; } = string.Empty;

    [JsonPropertyName("person")]

    public PersonDto Manager { get; set; } = new();

    [JsonPropertyName("department")]
    public DepartmentDto Department { get; set; } = new();
}
