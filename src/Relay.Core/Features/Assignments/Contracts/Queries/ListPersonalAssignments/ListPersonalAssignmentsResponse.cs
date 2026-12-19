using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments
{
    public class ListPersonalAssignmentsResponse
    {
        public List<ListPersonalAssignmentsAssignmentsResponse> Items { get; set; } = [];
        public int TotalCount { get; set; }
        public int PageSize { get; set; }
        public int PageNumber { get; set; }
    }

    public class ListPersonalAssignmentsAssignmentsResponse
    {
        public int? ParentId { get; set; }

        /// <summary>The parent's number and name: the personal list is flat across levels.</summary>
        public string? ParentCode { get; set; }

        public string? ParentName { get; set; }

        public bool IsLocked { get; set; }

        /// <summary>"Canceled with parent task".</summary>
        public bool CanceledByAncestor { get; set; }

        /// <summary>"Related to" links, stubs included.</summary>
        public int LinkCount { get; set; }

        public int Id { get; set; }

        public int Level { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public ListPersonalAssignmentsStateResponse State { get; set; }

        public DateTime DateStarted { get; set; }

        public DateTime DateOfExpectedCompletion { get; set; }

        public int PercentFinished { get; set; }

        public DateTime? DateClosed { get; set; }

        public List<ListPersonalAssignmentsPersonResponse> SolverList { get; set; } = [];

        public List<ListPersonalAssignmentsDepartmentResponse> Departments { get; set; } = [];
    }

    public enum ListPersonalAssignmentsStateResponse
    {
        [Display(Name = "Ongoing")]
        Ongoing,
        [Display(Name = "Completed")]
        Completed,
        [Display(Name = "Canceled")]
        Canceled
    }

    public class ListPersonalAssignmentsPersonResponse
    {
        public string DisplayName { get; set; } = string.Empty;

        public string GUID { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;
    }

    public class ListPersonalAssignmentsDepartmentResponse
    {
        public int Id { get; set; }

        public int Code { get; set; }
    }
}
