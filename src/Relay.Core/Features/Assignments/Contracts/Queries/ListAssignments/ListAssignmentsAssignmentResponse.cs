using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments
{
    public class ListAssignmentsAssignmentResponse
    {
        public int Id { get; set; }

        public int? ParentId { get; set; }

        /// <summary>The parent's number and name, so a sub-assignment found by search can say where it lives.</summary>
        public string? ParentCode { get; set; }

        public string? ParentName { get; set; }

        public int Level { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public AssignmentState State { get; set; }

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

        /// <summary>"Related to" links, stubs included.</summary>
        public int LinkCount { get; set; }

        /// <summary>True when this node itself carries the lock. Descendants of a locked node are not flagged.</summary>
        public bool IsLocked { get; set; }

        /// <summary>Already moved to the next year: it has a copy there.</summary>
        public bool IsTransfered { get; set; }

        /// <summary>"Canceled with parent task".</summary>
        public bool CanceledByAncestor { get; set; }
    }
}
