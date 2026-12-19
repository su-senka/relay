using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment;

public class EditAssignmentRequest
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public int State { get; set; }

    public DateTime? DateStarted { get; set; }

    public DateTime? DateOfExpectedCompletion { get; set; }

    public int PercentFinished { get; set; }

    public EditAssignmentCategoryRequest? Category { get; set; }

    public string? ResponsibleGuid { get; set; }

    public List<EditAssignmentPersonRequest> SolverList { get; set; } = [];

    public string Description { get; set; } = string.Empty;

    public List<EditAssignmentPersonRequest> NewCoworkers { get; set; } = [];

    public List<EditAssignmentPersonRequest> NewInformed { get; set; } = [];

    public List<EditAssignmentSectionRequest> NewSections { get; set; } = [];

    public List<EditAssignmentTagRequest> Tags { get; set; } = [];

    public string Note { get; set; } = string.Empty;

    public byte[] RowVersion { get; set; } = [];
}

public class EditAssignmentTagRequest
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class EditAssignmentCategoryRequest
{
    public int Id { get; set; }
    public required string Name { get; set; }
}
public enum EditAssignmentStateRequest
{
    [Display(Name = "Ongoing")]
    Ongoing,
    [Display(Name = "Completed")]
    Completed,
    [Display(Name = "Cancelled")]
    Canceled
}

public class EditAssignmentSectionRequest
{
    public int Id { get; set; }
    public required string Name { get; set; }
}
public class EditAssignmentPersonRequest
{
    public required string Guid { get; set; }
    public required string DisplayName { get; set; }
}
