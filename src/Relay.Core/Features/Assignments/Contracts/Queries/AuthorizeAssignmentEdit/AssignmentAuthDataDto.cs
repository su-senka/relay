using System.Text.Json.Serialization;

namespace Relay.Core.Features.Assignments.Contracts.Queries.AuthorizeAssignmentEdit;

public class AssignmentAuthDataDto
{
    [JsonPropertyName("assId")]
    public int AssId { get; set; }

    [JsonPropertyName("userGuid")]
    public Guid UserGuid { get; set; }

    [JsonPropertyName("departmentId")]
    public int DepartmentId { get; set; }
}
