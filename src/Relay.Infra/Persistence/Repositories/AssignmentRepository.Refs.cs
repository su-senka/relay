using Relay.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Extensions;

namespace Relay.Infra.Persistence.Repositories;

// `#` references to assignments in rich text. Every read filters by the
// viewer's visibility; the global query filter already hides deleted rows.
public partial class AssignmentRepository
{
    public async Task<List<LinkCandidate>> SearchVisibleAsync(
        string term, int take, IReadOnlyCollection<int> excludeIds, IReadOnlySet<int>? departmentIds,
        AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var text = term.Trim();
        var code = text.PrepareForComparison();
        if (text.Length == 0)
            return [];

        var excluded = excludeIds.ToList();

        // The same name and number tests as the list search. The number the person typed first: a code
        // that is the term, then one that starts with it, then the rest; within each the newest year. A
        // stored code starts with its department ("1000 26 001") and people type it without ("26 001"): both count.
        return await InDepartments(context.Assignments.AsNoTracking(), departmentIds)
            .Where(a => !excluded.Contains(a.Id))
            .Where(a => EF.Functions.Collate(a.Name, SearchCollation).Contains(text) || a.Code.Replace(" ", "").Contains(code))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .OrderBy(a =>
                a.Code.Replace(" ", "") == code || a.Code.Replace(" ", "") == a.PrimaryDepartment.Code.ToString() + code ? 0
                : a.Code.Replace(" ", "").StartsWith(code) || a.Code.Replace(" ", "").StartsWith(a.PrimaryDepartment.Code.ToString() + code) ? 1
                : 2)
            .ThenByDescending(a => a.Year).ThenBy(a => a.Code)
            .Take(take)
            .Select(a => new LinkCandidate(a.Id, a.Code, a.Name, a.State, a.DateOfExpectedCompletion, a.Year,
                a.PrimaryDepartment.Abbreviation, a.CanceledByAncestorId != null))
            .ToListAsync(ct);
    }

    public async Task<List<AssignmentRefRow>> GetAssignmentRefsAsync(
        IReadOnlyCollection<int> ids, AssignmentVisibilityContext visibility, CancellationToken ct = default,
        IReadOnlySet<int>? departmentIds = null)
    {
        if (ids.Count == 0)
            return [];

        var wanted = ids.Distinct().ToList();
        var rows = await InDepartments(context.Assignments.AsNoTracking(), departmentIds)
            .Where(a => wanted.Contains(a.Id))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(a => new
            {
                a.Id, a.Code, a.Name, a.State, a.DateOfExpectedCompletion, a.ParentId,
                CanceledByAncestor = a.CanceledByAncestorId != null,
                Solvers = a.AssignmentPeople.Where(p => p.Relationship == Relationship.Solver).Select(p => p.PersonGuid).ToList(),
            })
            .ToListAsync(ct);

        // The parent only when the viewer may open it too: otherwise its code and name stay unsaid.
        var parentIds = rows.Where(r => r.ParentId != null).Select(r => r.ParentId!.Value).Distinct().ToList();
        var parents = parentIds.Count == 0
            ? []
            : await context.Assignments.AsNoTracking()
                .Where(a => parentIds.Contains(a.Id))
                .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
                .Select(a => new { a.Id, a.Code, a.Name })
                .ToDictionaryAsync(a => a.Id, ct);

        return rows.Select(r => new AssignmentRefRow(
            r.Id, r.Code, r.Name, r.State, r.DateOfExpectedCompletion, r.CanceledByAncestor, r.Solvers,
            r.ParentId is int p && parents.TryGetValue(p, out var parent) ? new AssignmentRefParent(parent.Code, parent.Name) : null))
            .ToList();
    }

    /// <summary>Tasks of these departments, owned or shared in; all for null.</summary>
    private static IQueryable<Assignment> InDepartments(IQueryable<Assignment> query, IReadOnlySet<int>? departmentIds)
    {
        if (departmentIds is null)
            return query;
        var departments = departmentIds.ToList();
        return query.Where(a => departments.Contains(a.PrimaryDepartmentId) || a.AssignmentDepartments.Any(u => departments.Contains(u.DepartmentId)));
    }
}
