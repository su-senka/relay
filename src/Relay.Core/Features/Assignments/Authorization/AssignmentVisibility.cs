using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Assignments.Authorization;

public static class AssignmentVisibility
{
    public static Expression<Func<Assignment, bool>> InvolvedIn(Guid userGuid)
        => assignment => assignment.CreatedByGuid == userGuid
                      || assignment.ResponsibleGuid == userGuid
                      || assignment.AssignmentPeople.Any(p => p.PersonGuid == userGuid);

    /// <summary>Involvement widened to deputies, which authorization already honours but visibility did not.</summary>
    public static Expression<Func<Assignment, bool>> InvolvedInOrDeputyOf(Guid userGuid)
        => assignment => assignment.CreatedByGuid == userGuid
                      || assignment.ResponsibleGuid == userGuid
                      || assignment.CreatedBy.DeputyGuid == userGuid
                      || assignment.Responsible.DeputyGuid == userGuid
                      || assignment.AssignmentPeople.Any(p =>
                             p.PersonGuid == userGuid || p.Person.DeputyGuid == userGuid);

    /// <summary>
    /// The task's own position holder: holder (or deputy) of the function set on a top-level task. Under a
    /// lock they keep the whole tree, like a participant of the root.
    /// </summary>
    public static Expression<Func<Assignment, bool>> FunctionHolderOf(Guid userGuid)
        => assignment => assignment.ParentId == null
                      && assignment.Position != null
                      && (assignment.Position.ManagerGuid == userGuid
                          || assignment.Position.Manager.DeputyGuid == userGuid);

    /// <summary>
    /// The one visibility rule. For a viewer V and a candidate row R, R is visible iff:
    /// <list type="number">
    /// <item>V bypasses locks (super-admin, or admin of the department being read) and has department scope
    /// for R - today's open default, lock-blind; or</item>
    /// <item>V is directly involved in R - creator / responsible / participant / deputy of any of
    /// those - even when R is locked; or</item>
    /// <item>V is involved in an ancestor of R, which is what lets a lock owner see the subtree
    /// they walled off; or</item>
    /// <item>R is under no lock and V has department scope for R.</item>
    /// </list>
    /// Every <c>IsDescendantOf</c> operand comes from <paramref name="context"/> and is therefore a
    /// constant, so each term is an index range seek on <c>HierarchyPath</c>.
    /// </summary>
    /// <param name="departmentScope">
    /// The department-scope test for the read being performed - normally membership of the department whose
    /// grid is being listed. Pass <c>null</c> for reads that carry no department scope of their own
    /// (personal lists, code search), which leaves only involvement clauses 2 and 3.
    /// </param>
    /// <param name="rootsOnly">
    /// True when the caller has already constrained the query to root assignments
    /// (<c>ParentId == null</c>). A root has no ancestor assignment, so clause 3 can only fire
    /// reflexively - which clause 2 already covers - and "under a lock" collapses to the row's own
    /// <c>LockedAtUtc</c>. That removes every hierarchyid traversal from the default grid, which is
    /// the overwhelming majority of traffic.
    /// </param>
    public static Expression<Func<Assignment, bool>> VisibleTo(
        AssignmentVisibilityContext context,
        Expression<Func<Assignment, bool>>? departmentScope,
        bool rootsOnly = false)
    {
        var viewer = context.Viewer;
        var scoped = viewer.HasDepartmentScope ? departmentScope : null;

        // Lock-blind viewers get exactly the pre-lock behaviour.
        if (viewer.BypassesLocks)
            return scoped ?? (_ => true);

        var involved = InvolvedInOrDeputyOf(viewer.UserGuid);

        // Clause 3: anything at or below an assignment the viewer is involved in.
        if (!rootsOnly && context.InvolvedPaths.Count > 0)
        {
            // Strings, parsed in SQL: EF sends a primitive array as one JSON parameter (OPENJSON). An array of
            // hierarchyid cannot go that way (CLR types are refused in OPENJSON ... WITH) and a heavy creator's
            // paths (thousands) failed the list (PERF-03). The lock roots follow the same way: once EF turns one
            // array into JSON it does so for the others in the statement.
            var involvedPaths = context.InvolvedPaths.Select(p => p.ToString()).ToArray();
            involved = involved.Or(a => involvedPaths.Any(ip => a.HierarchyPath.IsDescendantOf(HierarchyId.Parse(ip))));
        }

        if (scoped is null)
            return involved;

        // Clause 4: the open department-wide default, minus anything under a lock - unless the task is in
        // a department the viewer administers (reads with no department key; see AssignmentViewer).
        if (!context.NoLocksExist)
        {
            Expression<Func<Assignment, bool>> open;
            if (rootsOnly)
            {
                open = NotLocked();
            }
            else
            {
                var lockRootPaths = context.LockRootPaths.Select(p => p.ToString()).ToArray();
                open = a => !lockRootPaths.Any(lp => a.HierarchyPath.IsDescendantOf(HierarchyId.Parse(lp)));
            }

            if (viewer.LockBypassDepartmentIds is { Count: > 0 } adminDepartments)
            {
                var ids = adminDepartments.ToArray();
                open = open.Or(a => a.AssignmentDepartments.Any(u => ids.Contains(u.DepartmentId)));
            }

            scoped = scoped.And(open);
        }

        return involved.Or(scoped);
    }

    /// <summary>
    /// The department-scope test used by the department-keyed reads: the assignment is shared to that department.
    /// </summary>
    public static Expression<Func<Assignment, bool>> InDepartment(int departmentId)
        => assignment => assignment.AssignmentDepartments.Any(department => department.DepartmentId == departmentId);

    /// <summary>
    /// Root-grid shortcut. The default grid filters <c>ParentId == null</c>, so "under a lock"
    /// degenerates to a column test with no traversal at all - the ~99% traffic case.
    /// </summary>
    public static Expression<Func<Assignment, bool>> NotLocked()
        => assignment => assignment.LockedAtUtc == null;
}
