namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// Builds the per-request <see cref="AssignmentVisibilityContext"/> that every user-facing
/// assignment read must filter through. One instance per request; the two small indexed queries
/// behind it run at most once.
/// </summary>
public interface IAssignmentVisibilityResolver
{
    /// <summary>
    /// For a read keyed to a department - a grid, a count, a year roll-up. The department-wide register is the caller's
    /// own department only; admins of any department and super-admins keep it for every department, anyone else sees just the
    /// tasks they are involved in. By-id reads stay org-wide.
    /// </summary>
    Task<AssignmentVisibilityContext> ForDepartmentAsync(int departmentId, CancellationToken ct = default);

    /// <summary>For a read keyed to one assignment - its children, its hierarchy node.</summary>
    Task<AssignmentVisibilityContext> ForAssignmentAsync(int assignmentId, CancellationToken ct = default);

    /// <summary>For a read with no department or assignment key of its own - code search, pinned list.</summary>
    Task<AssignmentVisibilityContext> ForCallerAsync(CancellationToken ct = default);

    /// <summary>
    /// Guards a read of one whole assignment (its detail, its edit data). Throws
    /// <see cref="KeyNotFoundException"/> - a 404 - both when the assignment does not exist and when
    /// the caller may not see it, so a guessed id tells nothing about what is behind a lock.
    /// </summary>
    Task EnsureVisibleAsync(int assignmentId, CancellationToken ct = default);

    /// <summary>
    /// Whether the caller may open this assignment, by the same rule as <see cref="EnsureVisibleAsync"/>;
    /// for a reference to another task that must not name it to someone who can't open it.
    /// </summary>
    Task<bool> IsVisibleAsync(int assignmentId, CancellationToken ct = default);
}
