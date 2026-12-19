namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// Who is reading, reduced to the three facts every assignment read needs.
/// </summary>
/// <param name="UserGuid">The caller. <see cref="Guid.Empty"/> for an unauthenticated principal.</param>
/// <param name="HasDepartmentScope">
/// Whether the caller gets the open, department-wide default at all (a department claim or super-admin).
/// </param>
/// <param name="BypassesLocks">
/// Whether locks are invisible to this caller. True for super-admins (the agreed oversight
/// backstop) and for admins of the department being read. Everyone else sees a locked subtree only
/// by being involved in it or in an ancestor of it.
/// </param>
/// <param name="LockBypassDepartmentIds">
/// For reads with no department of their own (code search, pinned): the departments whose locked tasks this
/// caller still sees, because they administer those departments. Never a global bypass, which there would
/// expose every department's locked tasks.
/// </param>
/// <param name="IsSuperAdmin">
/// Whether the caller is a super-admin. Used where a rule needs the role itself rather than the lock
/// bypass it implies (the search of attachment names, SEC-18).
/// </param>
public sealed record AssignmentViewer(
    Guid UserGuid, bool HasDepartmentScope, bool BypassesLocks = false, IReadOnlyList<int>? LockBypassDepartmentIds = null,
    bool IsSuperAdmin = false)
{
    public static readonly AssignmentViewer Anonymous = new(Guid.Empty, HasDepartmentScope: false);

    /// <summary>
    /// A viewer for server-side work that is not answering a user read - roll-ups, notification
    /// fan-out, transfers. Callers using this must not hand the rows to a user unfiltered.
    /// </summary>
    public static readonly AssignmentViewer System = new(Guid.Empty, HasDepartmentScope: true, BypassesLocks: true);
}
