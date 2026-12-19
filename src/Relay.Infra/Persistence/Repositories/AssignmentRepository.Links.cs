using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Extensions;

namespace Relay.Infra.Persistence.Repositories;

// "Related to" links. The link's query filter hides a link with a
// soft-deleted end, so nothing here tests DeletedAtUtc again.
public partial class AssignmentRepository
{
    public Task<AssignmentLink?> GetLinkAsync(int linkId, CancellationToken ct = default)
        => context.AssignmentLinks.SingleOrDefaultAsync(l => l.Id == linkId, ct);

    public Task<bool> LinkExistsAsync(int oneId, int otherId, CancellationToken ct = default)
    {
        var (a, b) = (Math.Min(oneId, otherId), Math.Max(oneId, otherId));
        return context.AssignmentLinks.AnyAsync(l => l.AssignmentAId == a && l.AssignmentBId == b, ct);
    }

    public void AddLink(AssignmentLink link) => context.AssignmentLinks.Add(link);

    public void RemoveLink(AssignmentLink link) => context.AssignmentLinks.Remove(link);

    private sealed record LinkRow(
        int LinkId, DateTime CreatedAtUtc, int OtherId, bool Visible, string Code, string Name, State State,
        DateTime DateOfExpectedCompletion, int Year, string DepartmentAbbreviation, bool CanceledByAncestor);

    public async Task<List<LinkedAssignment>> GetLinksAsync(
        int assignmentId, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var visibleIds = context.Assignments.Where(AssignmentVisibility.VisibleTo(visibility, _ => true)).Select(a => a.Id);
        var links = context.AssignmentLinks.AsNoTracking();

        // Each side of the pair in its own half: the other end is B where this one is A, and the
        // other way round. Plain shapes, so EF can put the two together in SQL.
        var asA = links.Where(l => l.AssignmentAId == assignmentId).Select(l => new
        {
            LinkId = l.Id, l.CreatedAtUtc, OtherId = l.AssignmentBId, Visible = visibleIds.Contains(l.AssignmentBId),
            l.AssignmentB.Code, l.AssignmentB.Name, l.AssignmentB.State, l.AssignmentB.DateOfExpectedCompletion,
            l.AssignmentB.Year, l.AssignmentB.PrimaryDepartment.Abbreviation, CanceledByAncestor = l.AssignmentB.CanceledByAncestorId != null,
        });
        var asB = links.Where(l => l.AssignmentBId == assignmentId).Select(l => new
        {
            LinkId = l.Id, l.CreatedAtUtc, OtherId = l.AssignmentAId, Visible = visibleIds.Contains(l.AssignmentAId),
            l.AssignmentA.Code, l.AssignmentA.Name, l.AssignmentA.State, l.AssignmentA.DateOfExpectedCompletion,
            l.AssignmentA.Year, l.AssignmentA.PrimaryDepartment.Abbreviation, CanceledByAncestor = l.AssignmentA.CanceledByAncestorId != null,
        });

        var rows = (await asA.Concat(asB).ToListAsync(ct))
            .Select(r => new LinkRow(r.LinkId, r.CreatedAtUtc, r.OtherId, r.Visible, r.Code, r.Name, r.State,
                r.DateOfExpectedCompletion, r.Year, r.Abbreviation, r.CanceledByAncestor));

        // A stub says nothing about the task: not its number, name, state or department.
        return rows
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => r.Visible
                ? new LinkedAssignment(r.LinkId, r.OtherId, true, r.Code, r.Name, r.State, r.DateOfExpectedCompletion,
                    r.Year, r.DepartmentAbbreviation, r.CanceledByAncestor, r.CreatedAtUtc)
                : new LinkedAssignment(r.LinkId, r.OtherId, false, null, null, null, null, null, null, false, r.CreatedAtUtc))
            .ToList();
    }

    public async Task<Dictionary<int, int>> CountLinksAsync(IReadOnlyCollection<int> assignmentIds, CancellationToken ct = default)
    {
        if (assignmentIds.Count == 0)
            return [];

        var ends = await GetLinkEndsAsync(assignmentIds, ct);
        return ends.GroupBy(e => e.AssignmentId).ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<List<(int AssignmentId, int OtherId)>> GetLinkEndsAsync(
        IReadOnlyCollection<int> assignmentIds, CancellationToken ct = default)
    {
        if (assignmentIds.Count == 0)
            return [];

        var ids = assignmentIds.Distinct().ToList();
        var pairs = await context.AssignmentLinks.AsNoTracking()
            .Where(l => ids.Contains(l.AssignmentAId) || ids.Contains(l.AssignmentBId))
            .Select(l => new { l.AssignmentAId, l.AssignmentBId })
            .ToListAsync(ct);

        var wanted = ids.ToHashSet();
        var ends = new List<(int, int)>();
        foreach (var p in pairs)
        {
            if (wanted.Contains(p.AssignmentAId)) ends.Add((p.AssignmentAId, p.AssignmentBId));
            if (wanted.Contains(p.AssignmentBId)) ends.Add((p.AssignmentBId, p.AssignmentAId));
        }

        return ends;
    }

    public async Task<IReadOnlySet<int>> HiddenAmongAsync(
        IReadOnlyCollection<int> assignmentIds, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        if (assignmentIds.Count == 0)
            return new HashSet<int>();

        var ids = assignmentIds.Distinct().ToList();
        var visible = await context.Assignments.AsNoTracking()
            .Where(a => ids.Contains(a.Id))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(a => a.Id)
            .ToListAsync(ct);

        return ids.Except(visible).ToHashSet();
    }

    public async Task<List<LinkCandidate>> SearchLinkCandidatesAsync(
        int assignmentId, string term, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var text = term.Trim();
        var code = text.PrepareForComparison();
        if (text.Length == 0)
            return [];

        var linked = context.AssignmentLinks
            .Where(l => l.AssignmentAId == assignmentId || l.AssignmentBId == assignmentId)
            .Select(l => l.AssignmentAId == assignmentId ? l.AssignmentBId : l.AssignmentAId);

        // The same name and number tests as the list search; the newest year first.
        return await context.Assignments.AsNoTracking()
            .Where(a => a.Id != assignmentId && !linked.Contains(a.Id))
            .Where(a => EF.Functions.Collate(a.Name, SearchCollation).Contains(text) || a.Code.Replace(" ", "").Contains(code))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .OrderByDescending(a => a.Year).ThenBy(a => a.Code)
            .Take(take)
            .Select(a => new LinkCandidate(a.Id, a.Code, a.Name, a.State, a.DateOfExpectedCompletion, a.Year,
                a.PrimaryDepartment.Abbreviation, a.CanceledByAncestorId != null))
            .ToListAsync(ct);
    }
}
