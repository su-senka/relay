using System.ComponentModel.DataAnnotations.Schema;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Models;

[NotMapped]
public class AssignmentGridFilters
{
    public bool IsGlobalSearch { get; set; }

    public int DepartmentId { get; set; }

    /// <summary>Null: every year.</summary>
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

    /// <inheritdoc cref="ListAssignmentsRequest.Search"/>
    public string? Search { get; set; }

    /// <inheritdoc cref="ListAssignmentsRequest.IncludeSubAssignments"/>
    public bool IncludeSubAssignments { get; set; }

    /// <inheritdoc cref="ListAssignmentsRequest.CodePrefix"/>
    public string? CodePrefix { get; set; }

    /// <summary>
    /// Every level with the toggle on or for a global search (Overdue tasks);
    /// otherwise top level only. A search alone no longer widens the list.
    /// </summary>
    public bool AllLevels => IsGlobalSearch || IncludeSubAssignments;

    public List<int> TagIds { get; set; } = [];

    /// <inheritdoc cref="ListAssignmentsRequest.TeamId"/>
    public int? TeamId { get; set; }

    public ListAssignmentsSortField? SortBy { get; set; }

    public bool SortDescending { get; set; }

    public static AssignmentGridFilters From(ListAssignmentsRequest request)
        => new()
        {
            IsGlobalSearch = request.IsGlobalSearch,
            DepartmentId = request.DepartmentId,
            Year = request.Year,
            Skip = request.Skip,
            Take = request.Take,
            Name = request.Name,
            States = request.States,
            Sections = request.Sections,
            Categories = request.Categories,
            Solver = request.Solver,
            Coworker = request.Coworker,
            DateCompletedFrom = request.DateCompletedFrom,
            DateCompletedTo = request.DateCompletedTo,
            Description = request.Description,
            Search = request.Search,
            IncludeSubAssignments = request.IncludeSubAssignments,
            CodePrefix = request.CodePrefix,
            TagIds = request.TagIds,
            TeamId = request.TeamId,
            SortBy = request.SortBy,
            SortDescending = request.SortDescending
        };
}
