using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments
{
    public class ListAssignmentsRequest
    {
        public bool IsGlobalSearch { get; set; }

        public int DepartmentId { get; set; }

        /// <summary>The year to list; null lists every year (the late-assignments view).</summary>
        public int? Year { get; set; }

        public int Skip { get; set; }

        public int Take { get; set; }

        public string Name { get; set; } = string.Empty;

        public List<ListAssignmentsRequestState>? States { get; set; }

        public List<int>? Sections { get; set; }

        public List<int>? Categories { get; set; }

        public string? Solver { get; set; }

        public string? Coworker { get; set; }

        public DateTime? DateCompletedFrom { get; set; }

        public DateTime? DateCompletedTo { get; set; }

        public string? Description { get; set; }

        /// <summary>
        /// One search term matched against name, number, description and the names of the
        /// assignment's attachments (any of them), ignoring case and diacritics. It searches the
        /// levels the list shows (<see cref="IncludeSubAssignments"/>), no more.
        /// </summary>
        public string? Search { get; set; }

        /// <summary>
        /// "Search sub-tasks": rows, search and filters reach every level (a flat list);
        /// otherwise top-level assignments only. Segment counts are all levels either way.
        /// </summary>
        public bool IncludeSubAssignments { get; set; }

        /// <summary>
        /// "Task number": the number after the department-code group, spaces ignored, as a prefix — "26111"
        /// is 26 111 and its subtree. A trailing "*" is allowed. It never hits the middle of a number.
        /// </summary>
        public string? CodePrefix { get; set; }

        public List<int> TagIds { get; set; } = [];

        /// <summary>"Team": tasks where a current member is Solver or Coworker.</summary>
        public int? TeamId { get; set; }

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
        [Display(Name = "Canceled")]
        Canceled,

        [Display(Name = "In review")]
        InReview = 3,
        [Display(Name = "Overdue")]
        Overdue = 4
    }
}
