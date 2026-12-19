namespace Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment
{
    public class CreateAssignmentRequest
    {
        public int PercentFinished { get; set; }
        public DateTime DateStarted { get; set; }
        public string? ReservedNumberGuid { get; set; }
        public int? ParentId { get; set; }
        public int Year { get; set; }
        /// <summary>Ignored: the level follows from <see cref="ParentId"/>. Kept so older clients that send it still bind.</summary>
        public int Level { get; set; }
        public string Name { get; set; } = "";

        public DateTime DateOfExpectedCompletion { get; set; }
        public int? CategoryId { get; set; }
        public string Description { get; set; } = "";
        public List<int> SectionIds { get; set; } = [];

        public string? ResponsibleGuid { get; set; }
        /// <summary>The position holder (a function of the creator's department); top-level assignments only.</summary>
        public int? PositionId { get; set; }
        public List<string> SolverGuids { get; set; } = [];
        public List<string> CoworkersGuids { get; set; } = [];
        public List<string> InformedGuids { get; set; } = [];
        public List<int> DepartmentIds { get; set; } = [];
        public List<CreateAssignmentTagRequest> Tags { get; set; } = [];
    }

    public class CreateAssignmentTagRequest
    {
        public int Id { get; set; }
        public required string Name { get; set; }
    }
}
