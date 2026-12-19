using Microsoft.EntityFrameworkCore;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// Everything the visibility predicate needs, materialised once per request so that every
/// <c>IsDescendantOf</c> operand in the resulting query is a constant and therefore seekable
/// against the <c>HierarchyPath</c> index.
/// </summary>
/// <param name="Viewer">Who is reading.</param>
/// <param name="InvolvedPaths">
/// Minimal roots of the assignments the viewer is involved in - as creator, responsible,
/// participant, or deputy of any of those. A viewer sees these and everything below them,
/// which is what lets a lock owner see the subtree they walled off.
/// </param>
/// <param name="LockRootPaths">
/// Minimal roots of every locked assignment. Kept tiny by design; see the "locks stay rare"
/// invariant. If this grows into the thousands the OR-of-constants degrades toward a scan.
/// </param>
public sealed record AssignmentVisibilityContext(
    AssignmentViewer Viewer,
    IReadOnlyList<HierarchyId> InvolvedPaths,
    IReadOnlyList<HierarchyId> LockRootPaths)
{
    /// <summary>
    /// For viewers locks do not apply to. No paths are needed: the predicate collapses to the
    /// plain department-wide default.
    /// </summary>
    public static AssignmentVisibilityContext LockBlind(AssignmentViewer viewer)
        => new(viewer with { BypassesLocks = true }, [], []);

    public static readonly AssignmentVisibilityContext System = LockBlind(AssignmentViewer.System);

    /// <summary>True when no lock exists anywhere, so no traversal is worth emitting.</summary>
    public bool NoLocksExist => LockRootPaths.Count == 0;

    /// <summary>
    /// Drops paths that are already covered by an ancestor in the same set, so the predicate
    /// emits one <c>IsDescendantOf</c> term per distinct subtree instead of one per row.
    /// </summary>
    public static IReadOnlyList<HierarchyId> ToMinimalRoots(IEnumerable<HierarchyId> paths)
    {
        var ordered = paths
            .Where(p => p is not null)
            .Distinct()
            .OrderBy(p => p.GetLevel())
            .ToList();

        var roots = new List<HierarchyId>(ordered.Count);
        foreach (var path in ordered)
        {
            if (!roots.Any(path.IsDescendantOf))
                roots.Add(path);
        }

        return roots;
    }
}
