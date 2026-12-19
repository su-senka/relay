using System.Text.Json.Serialization;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Sections.Models;
using Relay.Core.Features.Positions.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Tags.Models;
using Relay.Core.Features.Departments.Models;

namespace Relay.Core.Features.Assignments.Models;

public class AssignmentDetail
{
    [JsonPropertyName("parentId")]
    public int? ParentId { get; set; }

    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("year")]
    public int Year { get; set; }

    [JsonPropertyName("state")]
    public AssignmentState State { get; set; }

    [JsonPropertyName("priority")]
    public PriorityBo Priority { get; set; }

    [JsonPropertyName("dateStarted")]
    public DateTime DateStarted { get; set; }

    [JsonPropertyName("dateOfExpectedCompletion")]
    public DateTime DateOfExpectedCompletion { get; set; }

    [JsonPropertyName("percentFinished")]
    public int PercentFinished { get; set; }

    [JsonPropertyName("category")]
    public CategoryBo? Category { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("sections")]
    public List<SectionBo> Sections { get; set; } = [];

    [JsonPropertyName("owner")]
    public PersonDto? Responsible { get; set; }

    [JsonPropertyName("solverList")]
    public List<PersonDto> SolverList { get; set; } = [];

    [JsonPropertyName("createdBy")]
    public PersonDto CreatedBy { get; set; } = new();

    [JsonPropertyName("coworkers")]
    public List<PersonDto> Coworkers { get; set; } = [];

    [JsonPropertyName("informed")]
    public List<PersonDto> Informed { get; set; } = [];

    [JsonPropertyName("dateClosed")]
    public DateTime? DateClosed { get; set; }

    [JsonPropertyName("departments")]
    public List<DepartmentDto> Departments { get; set; } = [];

    [JsonPropertyName("tags")]
    public List<TagBo> Tags { get; set; } = [];

    [JsonPropertyName("rowVersion")]
    public byte[] RowVersion { get; set; } = null!;

    public bool IsShared => Departments.Count > 1;
}
