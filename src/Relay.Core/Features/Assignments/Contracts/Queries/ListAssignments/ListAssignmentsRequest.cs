using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments
{
    public class ListAssignmentsRequest
    {
        public bool IsGlobalSearch { get; set; }

        public int DepartmentId { get; set; }

        public int Year { get; set; }

        public int Skip { get; set; }

        public int Take { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public List<ListAssignmentsRequestState>? States { get; set; }

        public List<int>? Sections { get; set; }

        public List<int>? Categories { get; set; }

        public string? Solver { get; set; }

        public string? Coworker { get; set; }

        public DateTime? DateCompletedFrom { get; set; }

        public DateTime? DateCompletedTo { get; set; }

        public string? Description { get; set; }
        public List<int> TagIds { get; set; } = [];

        public ListAssignmentsSortField? SortBy { get; set; }

        public bool SortDescending { get; set; }
    }

    public enum ListAssignmentsSortField
    {
        Code = 0,
        Name = 1,
        DateStarted = 2,
        DateOfExpectedCompletion = 3,
        PercentFinished = 4,
        State = 5,
    }

    public enum ListAssignmentsRequestState
    {
        [Display(Name = "Ongoing")]
        Ongoing,
        [Display(Name = "Completed")]
        Completed,
        [Display(Name = "Cancelled")]
        Canceled,

        [Display(Name = "In review")]
        InReview = 3,
        [Display(Name = "Overdue")]
        Overdue = 4
    }
}
