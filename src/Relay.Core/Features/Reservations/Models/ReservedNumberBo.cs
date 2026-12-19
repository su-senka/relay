using System.Text.Json.Serialization;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Reservations.Models;

public class ReservedNumberBo
{
    [JsonPropertyName("guid")]
    public Guid Guid { get; set; }

    [JsonPropertyName("reservedNumber")]
    public short Number { get; set; }

    [JsonPropertyName("departmentId")]
    public int DepartmentId { get; set; }

    [JsonPropertyName("assignment")]
    public int? AssignmentId { get; set; }

    [JsonPropertyName("owner")]
    public PersonDto Owner { get; set; } = new();

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("year")]
    public int Year { get; set; }

    [JsonPropertyName("assignmentName")]
    public string AssignmentName { get; set; } = string.Empty;
}
