using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Commands.EditAssignment;

public class EditAssignmentRequestBo
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public EditAssignmentStateRequestBo State { get; set; }

    public DateTime DateStarted { get; set; }

    public DateTime DateOfExpectedCompletion { get; set; }

    public int PercentFinished { get; set; }

    public EditAssignmentCategoryRequestBo? Category { get; set; }

    public string? ResponsibleGuid { get; set; }

    public List<EditAssignmentPersonRequestBo> SolverList { get; set; } = [];

    public string Description { get; set; } = string.Empty;

    public List<EditAssignmentPersonRequestBo> NewCoworkers { get; set; } = [];

    public List<EditAssignmentPersonRequestBo> NewInformed { get; set; } = [];

    public List<EditAssignmentSectionRequestBo> NewSections { get; set; } = [];

    public List<EditAssignmentTagRequestBo> Tags { get; set; } = [];

    public string Note { get; set; } = string.Empty;

    public string AuthorGuid { get; set; } = string.Empty;

    public byte[] RowVersion { get; set; } = [];
}

public class EditAssignmentTagRequestBo
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class EditAssignmentCategoryRequestBo
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public enum EditAssignmentStateRequestBo
{
    [Display(Name = "Ongoing")]
    Ongoing,
    [Display(Name = "Completed")]
    Completed,
    [Display(Name = "Cancelled")]
    Canceled
}

public class EditAssignmentSectionRequestBo
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class EditAssignmentPersonRequestBo
{
    public required string Guid { get; set; }
    public required string DisplayName { get; set; }
}
