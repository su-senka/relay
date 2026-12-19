using System.Text.Json.Serialization;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Departments.Models;

namespace Relay.Core.Features.Assignments.Models;

public class AssignmentProjection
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

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("state")]
    public AssignmentState State { get; set; }

    [JsonPropertyName("owner")]
    public PersonDto? Responsible { get; set; }

    [JsonPropertyName("solverList")]
    public List<PersonDto> SolverList { get; set; } = [];

    [JsonPropertyName("coworkers")]
    public List<PersonDto> Coworkers { get; set; } = [];

    [JsonPropertyName("dateStarted")]
    public DateTime DateStarted { get; set; }

    [JsonPropertyName("dateOfExpectedCompletion")]
    public DateTime? DateOfExpectedCompletion { get; set; }

    [JsonPropertyName("sections")]
    public List<SectionBo> Sections { get; set; } = [];

    [JsonPropertyName("percentFinished")]
    public int PercentFinished { get; set; }

    [JsonPropertyName("category")]
    public CategoryBo? Category { get; set; }

    [JsonPropertyName("departments")]
    public List<DepartmentDto> Departments { get; set; } = [];

    [JsonPropertyName("hasChildren")]
    public bool HasChildren { get; set; }

    [JsonPropertyName("isLocked")]
    public bool IsLocked { get; set; }

    [JsonPropertyName("isTransfered")]
    public bool IsTransfered { get; set; }

    /// <summary>"Canceled with parent task": canceled with its ancestor, not on its own.</summary>
    [JsonPropertyName("canceledByAncestor")]
    public bool CanceledByAncestor { get; set; }

    [JsonPropertyName("year")]
    public int Year { get; set; }

    [JsonPropertyName("rowVersion")]
    public byte[] RowVersion { get; set; } = [];
}
