using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments
{
    public class ListPersonalAssingmentsRequest
    {
        public Guid PersonGuid { get; set; }
        public int YearFilter { get; set; } = 2026;
        public string CodeSearchValue { get; set; } = string.Empty;
        public string NameSearchValue { get; set; } = string.Empty;
        public string DescriptionSearchValue { get; set; } = string.Empty;
        public List<ListAssignmentsRequestState>? SelectedStates { get; set; }
        public List<int>? SelectedSectionIds { get; set; }
        public List<int>? SelectedCategoryIds { get; set; }
        public string? SelectedSolverGuid { get; set; }
        public string? SelectedCoworkerGuid { get; set; }
        public DateTime? DateCompletedFrom { get; set; }
        public DateTime? DateCompletedTo { get; set; }
        public IEnumerable<int>? SelectedTags { get; set; }

        /// <summary>"Team": tasks where a current member is Solver or Coworker.</summary>
        public int? TeamId { get; set; }
        public AssignmentParticipation? AssignmentParticipation { get; set; }

        /// <summary>
        /// The Personal tiles' picks: a row is listed when it matches any of them. Empty lists everything.
        /// </summary>
        public List<PersonalPick>? Picks { get; set; }

        /// <inheritdoc cref="ListAssignmentsRequest.Search"/>
        public string? Search { get; set; }

        /// <summary>
        /// "Search sub-tasks" on Personal view: on (the default) lists my assignments at every level; off keeps top-level ones only.
        /// </summary>
        public bool IncludeSubAssignments { get; set; } = true;

        /// <inheritdoc cref="ListAssignmentsRequest.CodePrefix"/>
        public string? CodePrefix { get; set; }

        /// <summary>Null keeps the old order; the web sends Code.</summary>
        public ListAssignmentsSortField? SortBy { get; set; }

        public bool SortDescending { get; set; }
        public int Skip { get; set; }
        public int Take { get; set; }
    }

    /// <summary>One Personal tile pick: a role (null: any role) in a state (null: any state).</summary>
    public record PersonalPick(AssignmentParticipation? Participation, ListAssignmentsRequestState? State);

    public enum AssignmentParticipation
    {
        [Display(Name = "Informed")]
        Informed,
        [Display(Name = "Coworker")]
        Coworking,
        /// <summary>The Solver (a Solver row); the name predates the Responsible.</summary>
        [Display(Name = "Solver")]
        Responsible,
        [Display(Name = "Created")]
        Created,
        /// <summary>The task's Responsible (<c>ResponsibleGuid</c>). Appended so the existing numbers keep their meaning.</summary>
        [Display(Name = "Responsible")]
        Owner
    }
}
