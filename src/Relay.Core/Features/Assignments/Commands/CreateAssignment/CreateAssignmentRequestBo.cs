namespace Relay.Core.Features.Assignments.Commands.CreateAssignment;

public class CreateAssignmentRequestBo
{

    public string CreatedByGuid { get; set; } = string.Empty;
    public DateTime DateStarted { get; set; } = DateTime.UtcNow;
    public int PercentFinished { get; set; } = 0;
    public CreateAssignmentStateRequestBo State { get; set; } = CreateAssignmentStateRequestBo.Ongoing;

    public string? ReservedNumberGuid { get; set; }
    public int? ParentId { get; set; }
    public int Year { get; set; }
    public int Level { get; set; }
    public string Name { get; set; } = string.Empty;

    public DateTime DateOfExpectedCompletion { get; set; }
    public int? CategoryId { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<int> SectionIds { get; set; } = [];
    public string? ResponsibleGuid { get; set; }
    public int? PositionId { get; set; }
    public List<string> SolverGuids { get; set; } = [];
    public List<string> CoworkerGuids { get; set; } = [];
    public List<string> InformedGuids { get; set; } = [];
    public List<int> DepartmentIds { get; set; } = [];
    public List<CreateAssignmentTagRequestBo> Tags { get; set; } = [];
}

public class CreateAssignmentTagRequestBo
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public enum CreateAssignmentStateRequestBo
{
    Ongoing,
    Completed,
    Canceled
}
