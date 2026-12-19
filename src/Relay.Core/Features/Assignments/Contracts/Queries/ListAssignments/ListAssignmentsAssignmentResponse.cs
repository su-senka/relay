namespace Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments
{
    public class ListAssignmentsAssignmentResponse
    {
        public int Id { get; set; }

        public int? ParentId { get; set; }

        public int Level { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public ListAssignmentsStateResponse State { get; set; }

        public ListAssignmentsPriorityResponse Priority { get; set; }

        public ListAssignmentsPersonResponse? Responsible { get; set; }

        public List<ListAssignmentsPersonResponse> SolverList { get; set; } = [];

        public List<ListAssignmentsPersonResponse> Coworkers { get; set; } = [];

        public DateTime DateStarted { get; set; }

        public DateTime? DateOfExpectedCompletion { get; set; }

        public List<ListAssignmentsSectionResponse> Sections { get; set; } = [];

        public int PercentFinished { get; set; }

        public ListAssignmentsCategoryResponse? Category { get; set; }

        public List<ListAssignmentsDepartmentResponse> Departments { get; set; } = [];

        public bool HasChildren { get; set; }
    }
}
