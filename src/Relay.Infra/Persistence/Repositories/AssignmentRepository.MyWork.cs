using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.MyWork;
using Relay.Core.Features.Persons.Overview;

namespace Relay.Infra.Persistence.Repositories;

// My work. Each block is one or two small queries over the chosen
// year, with the viewer's visibility applied, so a task locked away since appears in none.
public partial class AssignmentRepository
{
    private static readonly Expression<Func<Assignment, MyWorkTask>> AsMyWorkTask = a => new MyWorkTask(
        a.Id, a.Code, a.Name, a.State, a.DateOfExpectedCompletion, a.PercentFinished, a.CanceledByAncestorId != null);

    // A sub-task's creation and deletion are written as system on the parent, but a person did them
    // (as GetAssignmentHistoryHandler reads them).
    private static readonly Expression<Func<AssignmentChangeLogEntry, bool>> ByPerson = e =>
        !e.IsSystemGenerated
        || e.Kind == AssignmentChangeKind.SubAssignmentCreated
        || e.Kind == AssignmentChangeKind.SubAssignmentDeleted;

    private IQueryable<Assignment> VisibleInYear(int year, AssignmentVisibilityContext visibility)
        => context.Assignments.AsNoTracking()
            .Where(AssignmentYear.RunsIn(year, DateTime.Now))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true));

    public async Task RecordViewAsync(Guid personGuid, int assignmentId, DateTime nowUtc, CancellationToken ct = default)
    {
        var row = await context.AssignmentViews
            .SingleOrDefaultAsync(v => v.PersonGuid == personGuid && v.AssignmentId == assignmentId, ct);
        if (row is not null && nowUtc - row.LastViewedAtUtc < AssignmentView.Throttle)
            return;

        if (row is null)
        {
            row = new AssignmentView { PersonGuid = personGuid, AssignmentId = assignmentId, LastViewedAtUtc = nowUtc };
            context.AssignmentViews.Add(row);
        }
        else
        {
            row.LastViewedAtUtc = nowUtc;
        }

        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (context.Entry(row).State == EntityState.Added)
        {
            // The same first view, sent twice at once (a page opened in two tabs): the other one wrote it.
            context.Entry(row).State = EntityState.Detached;
            return;
        }

        var views = context.AssignmentViews.IgnoreQueryFilters().Where(v => v.PersonGuid == personGuid);
        var oldestKept = await views
            .OrderByDescending(v => v.LastViewedAtUtc)
            .Skip(AssignmentView.KeptPerPerson - 1)
            .Select(v => (DateTime?)v.LastViewedAtUtc)
            .FirstOrDefaultAsync(ct);
        if (oldestKept is { } cutoff)
            await views.Where(v => v.LastViewedAtUtc < cutoff).ExecuteDeleteAsync(ct);
    }

    public Task<MyWorkTaskPage> GetMyOpenWorkAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default)
        => PageAsync(
            VisibleInYear(year, visibility)
                .Where(a => a.State == State.Ongoing)
                .Where(a => a.AssignmentPeople.Any(p => p.PersonGuid == personGuid
                    && (p.Relationship == Relationship.Solver || p.Relationship == Relationship.Coworker))),
            take, ct);

    public Task<MyWorkTaskPage> GetAwaitingMyApprovalAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default)
        => PageAsync(
            VisibleInYear(year, visibility)
                .Where(a => a.State == State.InReview)
                .Where(ReviewApprovers.NamedApprover(personGuid)),
            take, ct);

    /// <summary>Earliest deadline first: Overdue, then Due soon, then the rest.</summary>
    private static async Task<MyWorkTaskPage> PageAsync(IQueryable<Assignment> query, int take, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = total == 0
            ? []
            : await query.OrderBy(a => a.DateOfExpectedCompletion).ThenBy(a => a.Code).Take(take).Select(AsMyWorkTask).ToListAsync(ct);
        return new MyWorkTaskPage(items, total);
    }

    public async Task<List<MyWorkRecent>> GetRecentlyViewedAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var rows = await (
                from v in context.AssignmentViews.AsNoTracking()
                join a in VisibleInYear(year, visibility) on v.AssignmentId equals a.Id
                where v.PersonGuid == personGuid
                orderby v.LastViewedAtUtc descending
                select new { At = v.LastViewedAtUtc, a.Id, a.Code, a.Name, a.State, a.DateOfExpectedCompletion, a.PercentFinished, CanceledByAncestor = a.CanceledByAncestorId != null })
            .Take(take)
            .ToListAsync(ct);

        return rows.Select(r => new MyWorkRecent(
            new MyWorkTask(r.Id, r.Code, r.Name, r.State, r.DateOfExpectedCompletion, r.PercentFinished, r.CanceledByAncestor),
            DateTime.SpecifyKind(r.At, DateTimeKind.Utc))).ToList();
    }

    public async Task<List<MyWorkRecent>> GetRecentlyChangedByAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var lastChange = context.ChangeLog.AsNoTracking()
            .Where(e => e.ActorGuid == personGuid)
            .Where(ByPerson)
            .GroupBy(e => e.AssignmentId)
            .Select(g => new { AssignmentId = g.Key, At = g.Max(e => e.OccurredAtUtc) });

        var rows = await (
                from c in lastChange
                join a in VisibleInYear(year, visibility) on c.AssignmentId equals a.Id
                orderby c.At descending
                select new { c.At, a.Id, a.Code, a.Name, a.State, a.DateOfExpectedCompletion, a.PercentFinished, CanceledByAncestor = a.CanceledByAncestorId != null })
            .Take(take)
            .ToListAsync(ct);

        return rows.Select(r => new MyWorkRecent(
            new MyWorkTask(r.Id, r.Code, r.Name, r.State, r.DateOfExpectedCompletion, r.PercentFinished, r.CanceledByAncestor),
            DateTime.SpecifyKind(r.At, DateTimeKind.Utc))).ToList();
    }

    /// <summary>The tasks whose activity the person sees: theirs, in the year, still visible.</summary>
    private IQueryable<Assignment> InvolvedInYear(Guid personGuid, int year, AssignmentVisibilityContext visibility)
        => VisibleInYear(year, visibility).Where(AssignmentVisibility.InvolvedIn(personGuid));

    public async Task<List<ActivityChange>> GetActivityChangesAsync(
        Guid personGuid, int year, DateTime sinceUtc, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var tasks = InvolvedInYear(personGuid, year, visibility);
        // Nothing dated after now (imported or seeded rows can be): it would top the feed for days.
        var nowUtc = DateTime.UtcNow;
        var entries = context.ChangeLog.AsNoTracking()
            .Where(e => e.OccurredAtUtc >= sinceUtc && e.OccurredAtUtc <= nowUtc && e.ActorGuid != personGuid)
            .Where(ByPerson)
            .Where(e => tasks.Any(a => a.Id == e.AssignmentId));

        // The newest saves first, then their rows: one save can write several kinds at once.
        var saves = await entries
            .GroupBy(e => new { e.CorrelationId, e.AssignmentId })
            .Select(g => new { g.Key.CorrelationId, g.Key.AssignmentId, At = g.Max(e => e.OccurredAtUtc) })
            .OrderByDescending(s => s.At)
            .Take(take)
            .ToListAsync(ct);
        if (saves.Count == 0)
            return [];

        var correlations = saves.Select(s => s.CorrelationId).Distinct().ToList();
        var ids = saves.Select(s => s.AssignmentId).Distinct().ToList();
        var rows = await entries
            .Where(e => correlations.Contains(e.CorrelationId))
            .Select(e => new { e.CorrelationId, e.AssignmentId, e.ActorGuid, e.Kind, e.Id })
            .ToListAsync(ct);
        var taskById = await context.Assignments.AsNoTracking()
            .Where(a => ids.Contains(a.Id))
            .Select(AsMyWorkTask)
            .ToDictionaryAsync(t => t.Id, ct);

        return saves.Select(s =>
        {
            var mine = rows.Where(r => r.CorrelationId == s.CorrelationId && r.AssignmentId == s.AssignmentId).OrderBy(r => r.Id).ToList();
            return new ActivityChange(
                taskById[s.AssignmentId], s.CorrelationId, mine[0].ActorGuid,
                DateTime.SpecifyKind(s.At, DateTimeKind.Utc), mine.Select(r => r.Kind).Distinct().ToList());
        }).ToList();
    }

    public async Task<List<ActivityComment>> GetActivityCommentsAsync(
        Guid personGuid, int year, DateTime sinceUtc, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        // Comments are stored in the server's local time (CommentsMapper: DateTime.Now).
        var sinceLocal = DateTime.SpecifyKind(sinceUtc, DateTimeKind.Utc).ToLocalTime();
        var nowLocal = DateTime.Now;
        var rows = await (
                from c in context.Comments.AsNoTracking()
                join a in InvolvedInYear(personGuid, year, visibility) on c.AssignmentId equals a.Id
                where c.DateCreated >= sinceLocal && c.DateCreated <= nowLocal && c.AuthorGuid != personGuid
                orderby c.DateCreated descending
                select new { c.Id, c.AuthorGuid, c.DateCreated, c.Text, TaskId = a.Id, a.Code, a.Name, a.State, a.DateOfExpectedCompletion, a.PercentFinished, CanceledByAncestor = a.CanceledByAncestorId != null })
            .Take(take)
            .ToListAsync(ct);

        return rows.Select(r => new ActivityComment(
            new MyWorkTask(r.TaskId, r.Code, r.Name, r.State, r.DateOfExpectedCompletion, r.PercentFinished, r.CanceledByAncestor),
            r.Id, r.AuthorGuid, DateTime.SpecifyKind(r.DateCreated, DateTimeKind.Local).ToUniversalTime(), r.Text)).ToList();
    }

    public async Task<PersonActivityStamps> GetActivityStampsAsync(
        Guid personGuid, DateTime fromUtc, DateTime toUtc, AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default)
    {
        var visible = context.Assignments.AsNoTracking()
            .Where(AssignmentVisibility.VisibleTo(visibility, departmentId is null ? null : AssignmentVisibility.InDepartment(departmentId.Value)));

        // One stamp per save: a save that renamed and re-dated a task is one thing done.
        var saves = await context.ChangeLog.AsNoTracking()
            .Where(e => e.ActorGuid == personGuid && e.OccurredAtUtc >= fromUtc && e.OccurredAtUtc < toUtc)
            .Where(ByPerson)
            .Where(e => visible.Any(a => a.Id == e.AssignmentId))
            .GroupBy(e => new { e.CorrelationId, e.AssignmentId })
            .Select(g => g.Min(e => e.OccurredAtUtc))
            .ToListAsync(ct);

        // Comments are stored in the server's local time (CommentsMapper: DateTime.Now).
        var fromLocal = DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc).ToLocalTime();
        var toLocal = DateTime.SpecifyKind(toUtc, DateTimeKind.Utc).ToLocalTime();
        var comments = await context.Comments.AsNoTracking()
            .Where(c => c.AuthorGuid == personGuid && c.DateCreated >= fromLocal && c.DateCreated < toLocal)
            .Where(c => visible.Any(a => a.Id == c.AssignmentId))
            .Select(c => c.DateCreated)
            .ToListAsync(ct);

        return new PersonActivityStamps(saves, comments);
    }

    public async Task<List<MyWorkTask>> GetPinnedTasksAsync(
        Guid personGuid, int year, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var visible = VisibleInYear(year, visibility).Select(a => a.Id);
        return await context.People
            .Where(p => p.GUID == personGuid)
            .SelectMany(p => p.PinnedAssignments)
            .Where(a => visible.Contains(a.Id))
            .OrderBy(a => a.Code)
            .Select(AsMyWorkTask)
            .ToListAsync(ct);
    }
}
