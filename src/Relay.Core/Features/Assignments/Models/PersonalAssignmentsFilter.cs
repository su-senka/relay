using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Models;

public class PersonalAssignmentsFilter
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

    /// <inheritdoc cref="Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments.ListPersonalAssingmentsRequest.TeamId"/>
    public int? TeamId { get; set; }
    public AssignmentParticipation? AssignmentParticipation { get; set; }
    public List<PersonalPick>? Picks { get; set; }
    public string? Search { get; set; }
    public bool IncludeSubAssignments { get; set; } = true;
    public string? CodePrefix { get; set; }
    public ListAssignmentsSortField? SortBy { get; set; }
    public bool SortDescending { get; set; }
    public int Skip { get; set; }
    public int Take { get; set; }
}
