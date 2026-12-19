using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;

public class ExportAssignmentsRequest
{
    /// <summary>The list's filters and sort; paging is ignored.</summary>
    public ListAssignmentsRequest Filters { get; set; } = new();

    public ExportFormat Format { get; set; } = ExportFormat.Xlsx;

    /// <summary>Follow each exported row with its sub-assignments.</summary>
    public bool IncludeSubAssignments { get; set; }

    /// <summary>When set, export only these rows (the list's selection), still within the filters.</summary>
    public List<int>? Ids { get; set; }
}

public enum ExportFormat
{
    Xlsx = 0,
    Csv = 1,
}

/// <summary>The personal list as a file. The person is always the caller (set by the API).</summary>
public class ExportPersonalAssignmentsRequest
{
    public Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments.ListPersonalAssingmentsRequest Filters { get; set; } = new();

    public ExportFormat Format { get; set; } = ExportFormat.Xlsx;

    /// <summary>When set, export only these rows (the selection), still within the filters.</summary>
    public List<int>? Ids { get; set; }
}
