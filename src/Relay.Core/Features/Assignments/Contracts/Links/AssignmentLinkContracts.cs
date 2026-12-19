using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Contracts.Links;

// "Related to".

public sealed record AddAssignmentLinkRequest(int TargetId);

/// <summary>
/// One link of a task. <see cref="Target"/> is null for a task the reader may not open: the page
/// says "A related task you can't access" and nothing more.
/// </summary>
public sealed class AssignmentLinkResponse
{
    public int Id { get; init; }
    public LinkedAssignmentResponse? Target { get; init; }
}

public sealed class LinkedAssignmentResponse
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public AssignmentState State { get; init; }
    public DateTime DateOfExpectedCompletion { get; init; }
    public int Year { get; init; }
    /// <summary>The department the task belongs to, e.g. "FIN".</summary>
    public string DepartmentAbbreviation { get; init; } = string.Empty;
    public bool CanceledByAncestor { get; init; }
}
