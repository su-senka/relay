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
        public AssignmentParticipation? AssignmentParticipation { get; set; }
        public int Skip { get; set; }
        public int Take { get; set; }
    }

    public enum AssignmentParticipation
    {
        [Display(Name = "Informed")]
        Informed,
        [Display(Name = "Coworker")]
        Coworking,
        [Display(Name = "Responsible")]
        Responsible,
        [Display(Name = "Created")]
        Created
    }
}
