using System.Text.Json.Serialization;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Reservations.Models;
using Relay.Core.Features.Departments.Models;

namespace Relay.Core.Features.Assignments.Models;

public class AssignmentBaseData
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("parentId")]
    public int? ParentId { get; set; }

    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("dateCreated")]
    public DateTime DateCreated { get; set; }

    [JsonPropertyName("state")]
    public AssignmentState State { get; set; }

    [JsonPropertyName("isTransfered")]
    public bool IsTransfered { get; set; }

    [JsonPropertyName("reservations")]
    public IEnumerable<ReservedNumberBo> Reservations { get; set; } = [];

    [JsonPropertyName("departments")]
    public List<DepartmentDto> Departments { get; set; } = [];

    [JsonPropertyName("transferedFromAssignment")]
    public AssignmentBaseData? TransferedFromAssignment { get; set; }

    public bool IsShared => Departments.Count > 1;

    [JsonPropertyName("isPinned")]
    public bool IsPinned { get; set; }
}
