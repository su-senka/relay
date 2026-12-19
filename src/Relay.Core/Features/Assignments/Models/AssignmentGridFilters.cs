using System.ComponentModel.DataAnnotations.Schema;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Models;

[NotMapped]
public class AssignmentGridFilters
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
