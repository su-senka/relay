using System.Text.Json.Serialization;

namespace Relay.Core.Features.Reservations.Contracts.Commands.CreateReservedNumber;

public class CreateReservedNumberRequest
{
    [JsonPropertyName("reservedNumber")]
    public short Number { get; set; }

    [JsonPropertyName("departmentId")]
    public int DepartmentId { get; set; }

    [JsonPropertyName("assignment")]
    public int? AssignmentId { get; set; }

    [JsonPropertyName("owner")]
    public string OwnerId { get; set; } = string.Empty;

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("year")]
    public int Year { get; set; }
}
