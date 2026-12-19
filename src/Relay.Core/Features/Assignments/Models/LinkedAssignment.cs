using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Models;

/// <summary>
/// The other end of a "Related to" link as the reader sees it. A task
/// the reader may not open is a stub: its id only, nothing else about it.
/// </summary>
public sealed record LinkedAssignment(
    int LinkId,
    int OtherId,
    bool Visible,
    string? Code,
    string? Name,
    State? State,
    DateTime? DateOfExpectedCompletion,
    int? Year,
    string? DepartmentAbbreviation,
    bool CanceledByAncestor,
    DateTime CreatedAtUtc);

/// <summary>A task the link picker offers: any level, department and year the reader may open.</summary>
public sealed record LinkCandidate(
    int Id,
    string Code,
    string Name,
    State State,
    DateTime DateOfExpectedCompletion,
    int Year,
    string DepartmentAbbreviation,
    bool CanceledByAncestor);

/// <summary>
/// A `#` reference the reader may open: enough to draw its chip and preview.
/// <paramref name="Parent"/> is null at the top level and when the reader may not open the parent.
/// </summary>
public sealed record AssignmentRefRow(
    int Id,
    string Code,
    string Name,
    State State,
    DateTime DateOfExpectedCompletion,
    bool CanceledByAncestor,
    IReadOnlyList<Guid> SolverGuids,
    AssignmentRefParent? Parent);

public sealed record AssignmentRefParent(string Code, string Name);
