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

    /// <summary>The position holder of a top-level assignment, with whoever holds the function now.</summary>
    [JsonPropertyName("position")]
    public AssignmentPositionDto? Position { get; set; }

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

    /// <summary>When the assignment was created (Details › "Created by … · date").</summary>
    [JsonPropertyName("dateCreated")]
    public DateTime DateCreated { get; set; }

    [JsonPropertyName("departments")]
    public List<DepartmentDto> Departments { get; set; } = [];

    /// <summary>The department the assignment belongs to; the others in <see cref="Departments"/> share it.</summary>
    [JsonPropertyName("primaryDepartmentId")]
    public int PrimaryDepartmentId { get; set; }

    [JsonPropertyName("tags")]
    public List<TagBo> Tags { get; set; } = [];

    [JsonPropertyName("isLocked")]
    public bool IsLocked { get; set; }

    /// <summary>Already moved to the next year: it has a copy there.</summary>
    [JsonPropertyName("isTransfered")]
    public bool IsTransfered { get; set; }

    /// <summary>
    /// Set while it is "Canceled with parent task": the ancestor whose cancel carried it
    /// along and whose reopen brings it back. It cannot be reopened on its own meanwhile.
    /// </summary>
    [JsonPropertyName("canceledByAncestor")]
    public AncestorRefDto? CanceledByAncestor { get; set; }

    /// <summary>Open sub-tasks at any depth a cancel would carry along, for the confirmation.</summary>
    [JsonPropertyName("openDescendantCount")]
    public int OpenDescendantCount { get; set; }

    [JsonPropertyName("lockedAtUtc")]
    public DateTime? LockedAtUtc { get; set; }

    [JsonPropertyName("lockedBy")]
    public PersonDto? LockedBy { get; set; }

    [JsonPropertyName("rowVersion")]
    public byte[] RowVersion { get; set; } = null!;

    /// <summary>
    /// Whether the caller may read this assignment's attachments (and the history entries that
    /// name them). Someone who can see the assignment may still not see its files; clients use
    /// this to leave the attachments out instead of asking for a list they'd be refused.
    /// </summary>
    [JsonPropertyName("canReadAttachments")]
    public bool CanReadAttachments { get; set; }

    /// <summary>1 for a top-level assignment, from the hierarchy path (the stored <see cref="Level"/> is not trusted).</summary>
    [JsonPropertyName("depth")]
    public int Depth { get; set; }

    /// <summary>Has live sub-tasks: its % is computed from them and cannot be set by hand.</summary>
    [JsonPropertyName("hasChildren")]
    public bool HasChildren { get; set; }

    /// <summary>The assignment itself is ready to be sent for review (state, %, sub-tasks), whoever asks.</summary>
    [JsonIgnore]
    public bool IsReadyForReview { get; set; }

    /// <summary>The caller is one who may send it for review (Solver, their deputy, admins), ready or not.</summary>
    [JsonPropertyName("isReviewSubmitter")]
    public bool IsReviewSubmitter { get; set; }

    /// <summary>The caller may send it for review now: the server's own rule, not a client guess.</summary>
    [JsonPropertyName("canSubmitForReview")]
    public bool CanSubmitForReview { get; set; }

    /// <summary>It is in review and the caller may approve or return it.</summary>
    [JsonPropertyName("canApproveReview")]
    public bool CanApproveReview { get; set; }

    /// <summary>The caller may create a sub-task under it (who, not when: the state rule is the client's too).</summary>
    [JsonPropertyName("canCreateSubAssignment")]
    public bool CanCreateSubAssignment { get; set; }

    public bool IsShared => Departments.Count > 1;
}

/// <summary>
/// The ancestor whose cancel carried this task along. All null when the reader may not open it
/// (a lock): they learn that it happened, not which task it was.
/// </summary>
public class AncestorRefDto
{
    [JsonPropertyName("id")]
    public int? Id { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public class AssignmentPositionDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("abbreviation")]
    public string Abbreviation { get; set; } = string.Empty;

    [JsonPropertyName("positionName")]
    public string PositionName { get; set; } = string.Empty;

    [JsonPropertyName("manager")]
    public PersonDto? Manager { get; set; }
}
