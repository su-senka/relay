using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Common.Extensions;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Extensions;
using Relay.Infra.Persistence.Context;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;
using Relay.Core.Features.Persons.Overview;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;

namespace Relay.Infra.Persistence.Repositories;

public partial class AssignmentRepository(RelayContext context) : IAssignmentRepository
{
    /// <summary>
    /// The two small indexed queries the visibility predicate is built from. Both anchor on
    /// indexed columns and return tens of rows, so this runs once per request and costs little.
    /// </summary>
    public async Task<AssignmentVisibilityContext> LoadVisibilityContextAsync(
        AssignmentViewer viewer, CancellationToken ct = default)
    {
        // A lock-blind viewer needs no paths: the predicate collapses to the department-wide default.
        if (viewer.BypassesLocks)
            return AssignmentVisibilityContext.LockBlind(viewer);

        var lockRoots = await context.Assignments
            .AsNoTracking()
            .Where(a => a.LockedAtUtc != null)
            .Select(a => a.HierarchyPath)
            .ToListAsync(ct);

        // With nothing locked anywhere the predicate degenerates to today's behaviour, so the
        // involved-paths fetch is pure waste.
        if (lockRoots.Count == 0)
            return new AssignmentVisibilityContext(viewer, [], []);

        var involvedPaths = viewer.UserGuid == Guid.Empty
            ? []
            : await context.Assignments
                .AsNoTracking()
                .Where(AssignmentVisibility.InvolvedInOrDeputyOf(viewer.UserGuid))
                .Select(a => a.HierarchyPath)
                .ToListAsync(ct);

        // The task's own position holder keeps a locked tree (SEC-04). Only trees holding a lock are added:
        // unlocked trees are visible through the department-wide default, and every function-held root would
        // only lengthen the parameter list.
        var lockedFunctionRoots = new List<HierarchyId>();
        if (viewer.UserGuid != Guid.Empty)
        {
            var functionRoots = await context.Assignments
                .AsNoTracking()
                .Where(AssignmentVisibility.FunctionHolderOf(viewer.UserGuid))
                .Select(a => a.HierarchyPath)
                .ToListAsync(ct);
            lockedFunctionRoots = functionRoots.Where(root => lockRoots.Any(l => l.IsDescendantOf(root))).ToList();
        }

        return new AssignmentVisibilityContext(
            viewer,
            AssignmentVisibilityContext.ToMinimalRoots(involvedPaths.Concat(lockedFunctionRoots)),
            AssignmentVisibilityContext.ToMinimalRoots(lockRoots));
    }

    public async Task<bool> IsUnderLockAsync(int assignmentId, CancellationToken ct = default)
    {
        var path = await context.Assignments
            .AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => a.HierarchyPath)
            .FirstOrDefaultAsync(ct);

        if (path is null)
            return false;

        var ancestorPaths = PathAndAncestors(path);
        return await context.Assignments
            .AsNoTracking()
            .Where(a => a.LockedAtUtc != null)
            .AnyAsync(a => ancestorPaths.Contains(a.HierarchyPath), ct);
    }

    /// <summary>
    /// Clause 3 of the visibility rule, as a single-row authorization check: is the caller involved
    /// in this assignment or in one of its ancestors (or the holder of the function set on its top-level
    /// ancestor, SEC-04)? Deliberately narrower than
    /// <see cref="HasDirectParticipationInRootTreeAsync"/>, which also grants on sibling branches.
    /// </summary>
    public async Task<bool> HasDirectParticipationInAncestorChainAsync(
        int assignmentId, Guid userGuid, CancellationToken ct = default)
    {
        var path = await context.Assignments
            .AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => a.HierarchyPath)
            .FirstOrDefaultAsync(ct);

        if (path is null)
            return false;

        var ancestorPaths = PathAndAncestors(path);
        return await context.Assignments
            .AsNoTracking()
            .Where(a => ancestorPaths.Contains(a.HierarchyPath))
            .Where(AssignmentVisibility.InvolvedInOrDeputyOf(userGuid).Or(AssignmentVisibility.FunctionHolderOf(userGuid)))
            .AnyAsync(ct);
    }

    public async Task<List<AssignmentListItem>> GetSubordinatesWithIncludesAsync(
        int id, AssignmentVisibilityContext visibility)
    {
        // Children in number order, so an expanded row reads like the register.
        var query = WithListIncludes(context.Assignments.AsNoTracking()
            .Where(x => x.ParentId == id)
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true)))
            .OrderBy(x => x.Code);

        var result = await query.ToListAsync();

        var resultIds = result.Select(x => x.Id).ToList();
        var idsWithChildren = await context.Assignments
            .Where(x => x.ParentId != null && resultIds.Contains(x.ParentId.Value))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(x => x.ParentId!.Value)
            .Distinct()
            .ToListAsync();

        return result
            .Select(a => new AssignmentListItem(a, idsWithChildren.Contains(a.Id)))
            .ToList();
    }

    public async Task<List<AssignmentListItem>> GetChildrenOfAsync(
        IReadOnlyCollection<int> parentIds, int? departmentId, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var ids = parentIds.Distinct().ToList();
        // The department the list is keyed on scopes the rows, as the tree grid does (GetGridTreeAsync).
        // Without it, an admin's lock bypass would reach every department (SEC-03).
        Expression<Func<Assignment, bool>> departmentScope = departmentId is int u ? AssignmentVisibility.InDepartment(u) : _ => true;
        var result = await WithListIncludes(context.Assignments.AsNoTracking()
                .Where(x => x.ParentId != null && ids.Contains(x.ParentId.Value))
                .Where(AssignmentVisibility.VisibleTo(visibility, departmentScope)))
            .OrderBy(x => x.Code)
            .ToListAsync(ct);

        var withChildren = await IdsWithVisibleChildrenAsync(result.Select(x => x.Id).ToList(), visibility, departmentScope, ct);
        return result.Select(a => new AssignmentListItem(a, withChildren.Contains(a.Id))).ToList();
    }

    public async Task<AssignmentTreePage> GetGridTreeAsync(
        AssignmentGridFilters filters, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var searchable = await AttachmentNamesSearchableAsync(visibility, filters.Search, ct);
        return await BuildTreePageAsync(
            FilteredListQuery(filters, visibility, searchable, allLevels: true),
            AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(filters.DepartmentId)),
            visibility, AssignmentVisibility.InDepartment(filters.DepartmentId), filters.Search, searchable, filters.SortBy, filters.SortDescending, filters.Skip, filters.Take, ct);
    }

    public async Task<AssignmentTreePage> GetPersonalTreeAsync(
        PersonalAssignmentsFilter filters, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        filters.IncludeSubAssignments = true;
        var searchable = await AttachmentNamesSearchableAsync(visibility, filters.Search, ct);
        // The person's own tasks span departments, so an ancestor shows whenever its detail would open.
        return await BuildTreePageAsync(
            ApplyPersonalFilters(context.Assignments.AsNoTracking(), filters, searchable),
            AssignmentVisibility.VisibleTo(visibility, _ => true),
            visibility, _ => true, filters.Search, searchable, filters.SortBy, filters.SortDescending, filters.Skip, filters.Take, ct);
    }

    /// <summary>
    /// The most nodes one page of the tree carries; the list loads the next page as the reader
    /// scrolls. A broad search ("docx" is in half the attachments) or filter over big trees ends
    /// the page early, never in the middle of a tree; the first tree of a page always comes whole.
    /// Every node is a table row on screen, so this bounds the first paint as much as the request.
    /// </summary>
    private const int TreePageMaxNodes = 300;

    /// <summary>
    /// The trees holding <paramref name="matched"/> rows, paged by top-level assignment in the list's
    /// order. The search runs once, for the ids of every match and their parents; the counts, the
    /// trees and the page all come from those. Ancestors are found by walking parent ids (integer
    /// seeks), never by comparing two hierarchy columns, which no index can serve. An ancestor
    /// <paramref name="visible"/> excludes comes back without its assignment: a placeholder.
    /// </summary>
    private async Task<AssignmentTreePage> BuildTreePageAsync(
        IQueryable<Assignment> matched,
        Expression<Func<Assignment, bool>> visible,
        AssignmentVisibilityContext visibility,
        Expression<Func<Assignment, bool>> departmentScope,
        string? search,
        Expression<Func<Assignment, bool>> attachmentsSearchable,
        ListAssignmentsSortField? sortBy,
        bool descending,
        int skip,
        int take,
        CancellationToken ct)
    {
        // The one pass of the search (a substring test no index serves) over the table.
        var hits = await matched
            .Select(m => new { m.Id, m.ParentId })
            .ToListAsync(ct);
        var matchCount = hits.Count;
        if (matchCount == 0)
            return new AssignmentTreePage([], 0, 0, 0);

        // Up the parent ids, one level per query, until every chain reaches its top.
        var parentOf = hits.ToDictionary(h => h.Id, h => h.ParentId);
        var missing = parentOf.Values.OfType<int>().Where(id => !parentOf.ContainsKey(id)).Distinct().ToList();
        while (missing.Count > 0)
        {
            var found = await context.Assignments.AsNoTracking()
                .Where(a => missing.Contains(a.Id))
                .Select(a => new { a.Id, a.ParentId })
                .ToListAsync(ct);
            foreach (var a in found)
                parentOf[a.Id] = a.ParentId;
            missing = found.Select(a => a.ParentId).OfType<int>().Where(id => !parentOf.ContainsKey(id)).Distinct().ToList();
        }

        int? RootOf(int id)
        {
            for (var current = id; ; )
            {
                if (!parentOf.TryGetValue(current, out var parent))
                    return null;
                if (parent is not int next)
                    return current;
                current = next;
            }
        }

        var byRoot = parentOf.Keys
            .Select(id => (Id: id, Root: RootOf(id)))
            .Where(x => x.Root is not null)
            .GroupBy(x => x.Root!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());

        var rootIds = byRoot.Keys.ToList();
        var rootCount = rootIds.Count;
        var pageRoots = await ApplyOrder(context.Assignments.AsNoTracking().Where(r => rootIds.Contains(r.Id)), sortBy, descending)
            .Skip(skip).Take(take)
            .Select(r => new { r.Id })
            .ToListAsync(ct);
        if (pageRoots.Count == 0)
            return new AssignmentTreePage([], rootCount, 0, matchCount);

        var kept = new List<int>();
        var rootsTaken = 0;
        foreach (var root in pageRoots)
        {
            var nodes = byRoot.GetValueOrDefault(root.Id) ?? [root.Id];
            if (rootsTaken > 0 && kept.Count + nodes.Count > TreePageMaxNodes)
                break;
            kept.AddRange(nodes);
            rootsTaken++;
        }

        var rows = await WithListIncludes(context.Assignments.AsNoTracking()
                .Where(a => kept.Contains(a.Id))
                .Where(visible))
            .ToListAsync(ct);
        var byId = rows.ToDictionary(r => r.Id);
        var withChildren = await IdsWithVisibleChildrenAsync(kept, visibility, departmentScope, ct);

        var hitIds = hits.Select(h => h.Id).Where(byId.ContainsKey).ToList();
        if (!string.IsNullOrWhiteSpace(search))
        {
            // File names count only where the reader may open the attachments (SEC-18).
            hitIds = await context.Assignments.AsNoTracking()
                .Where(a => hitIds.Contains(a.Id))
                .Where(attachmentsSearchable)
                .Select(a => a.Id)
                .ToListAsync(ct);
        }
        var inAttachment = string.IsNullOrWhiteSpace(search)
            ? []
            : (await context.Attachments.AsNoTracking()
                .Where(a => hitIds.Contains(a.AssignmentId) && a.DateDeleted == null && !a.IsHidden
                            && EF.Functions.Collate(a.Name, SearchCollation).Contains(search.Trim()))
                .Select(a => a.AssignmentId)
                .Distinct()
                .ToListAsync(ct)).ToHashSet();

        var keptSet = kept.ToHashSet();
        var childrenOf = kept
            .Where(id => parentOf[id] is int parent && keptSet.Contains(parent))
            .GroupBy(id => parentOf[id]!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var hitSet = hits.Select(h => h.Id).ToHashSet();
        var order = new TreeSiblingOrder(sortBy, descending);

        var result = new List<AssignmentTreeNode>(kept.Count);
        void Visit(int id, int depth)
        {
            var assignment = byId.GetValueOrDefault(id);
            var children = childrenOf.GetValueOrDefault(id) ?? [];
            result.Add(new AssignmentTreeNode(
                id, parentOf[id], depth, assignment,
                HasChildren: children.Count > 0 || withChildren.Contains(id),
                Matches: hitSet.Contains(id),
                MatchedInAttachment: inAttachment.Contains(id)));
            foreach (var child in children.OrderBy(c => byId.GetValueOrDefault(c), order))
                Visit(child, depth + 1);
        }

        foreach (var root in pageRoots.Take(rootsTaken))
            Visit(root.Id, 0);

        return new AssignmentTreePage(result, rootCount, rootsTaken, matchCount);
    }

    private async Task<HashSet<int>> IdsWithVisibleChildrenAsync(
        List<int> ids, AssignmentVisibilityContext visibility, Expression<Func<Assignment, bool>> departmentScope, CancellationToken ct)
        => (await context.Assignments
            .Where(x => x.ParentId != null && ids.Contains(x.ParentId.Value))
            .Where(AssignmentVisibility.VisibleTo(visibility, departmentScope))
            .Select(x => x.ParentId!.Value)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

    /// <summary>
    /// Siblings in the tree, in the list's own order (as <see cref="ApplyOrder"/> sorts the top
    /// level), then by number. A placeholder (null) goes last.
    /// </summary>
    private sealed class TreeSiblingOrder(ListAssignmentsSortField? sortBy, bool descending) : IComparer<Assignment?>
    {
        private static readonly StringComparer ByName = StringComparer.InvariantCultureIgnoreCase;

        public int Compare(Assignment? x, Assignment? y)
        {
            if (x is null || y is null)
                return x is null ? (y is null ? 0 : 1) : -1;

            var byField = sortBy switch
            {
                ListAssignmentsSortField.Name => ByName.Compare(x.Name, y.Name),
                ListAssignmentsSortField.DateStarted => x.DateStarted.CompareTo(y.DateStarted),
                ListAssignmentsSortField.DateOfExpectedCompletion => x.DateOfExpectedCompletion.CompareTo(y.DateOfExpectedCompletion),
                ListAssignmentsSortField.PercentFinished => x.PercentFinished.CompareTo(y.PercentFinished),
                ListAssignmentsSortField.State => x.State.CompareTo(y.State),
                _ => string.CompareOrdinal(x.Code, y.Code),
            };
            if (descending)
                byField = -byField;
            return byField != 0 ? byField : string.CompareOrdinal(x.Code, y.Code);
        }
    }

    public async Task<PagedResult<Assignment>> GetPersonalAssignments(
        PersonalAssignmentsFilter filtersDto, AssignmentVisibilityContext? visibility = null)
    {
        var searchable = await AttachmentNamesSearchableAsync(visibility, filtersDto.Search);
        var query = ApplyPersonalFilters(context.Assignments.AsNoTracking(), filtersDto, searchable);

        var totalCount = await query.CountAsync();
        var resultItems = await WithListIncludes(query).Skip(filtersDto.Skip).Take(filtersDto.Take).ToListAsync();
        return new PagedResult<Assignment>
        {
            Items = resultItems,
            TotalCount = totalCount,
            PageSize = filtersDto.Take,
            PageNumber = filtersDto.Skip / filtersDto.Take + 1
        };
    }

    public async Task<PagedResult<AssignmentListItem>> GetPrimaryByYearWithIncludesAsync(AssignmentGridFilters filters, AssignmentVisibilityContext visibility)
    {
        var searchable = await AttachmentNamesSearchableAsync(visibility, filters.Search);
        var query = ApplyOrder(FilteredListQuery(filters, visibility, searchable), filters.SortBy, filters.SortDescending);

        var totalCount = await query.CountAsync();
        var resultItems = await WithListIncludes(query).Skip(filters.Skip).Take(filters.Take).ToListAsync();

        var resultIds = resultItems.Select(x => x.Id).ToList();
        var idsWithChildren = await context.Assignments
            .Where(x => x.ParentId != null && resultIds.Contains(x.ParentId.Value))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(x => x.ParentId!.Value)
            .Distinct()
            .ToListAsync();
        var items = resultItems
            .Select(a => new AssignmentListItem(a, idsWithChildren.Contains(a.Id)))
            .ToList();

        return new PagedResult<AssignmentListItem>
        {
            Items = items,
            TotalCount = totalCount,
            PageSize = filters.Take,
            PageNumber = filters.Skip / filters.Take + 1
        };
    }

    public async Task<AssignmentStateCounts> GetStateCountsAsync(
        AssignmentGridFilters filters, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        // Segment counts follow the list: its search and filters, and its levels (top level only
        // unless "Search sub-tasks" is on), so "All" is the number of rows the list has.
        var searchable = await AttachmentNamesSearchableAsync(visibility, filters.Search, ct);
        var query = FilteredListQuery(filters, visibility, searchable, applyStates: false);

        var byState = await query
            .GroupBy(x => x.State)
            .Select(g => new { State = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        // Same cut-off as the "Overdue" filter (FilterByStates), so a segment's count always
        // equals the number of rows it shows. Ongoing and Overdue are disjoint: an ongoing
        // task is in exactly one of them.
        var now = DateTime.Now;
        var overdue = await query.CountAsync(x => x.State == State.Ongoing && x.DateOfExpectedCompletion <= now, ct);

        int Of(State state) => byState.FirstOrDefault(x => x.State == state)?.Count ?? 0;

        return new AssignmentStateCounts(
            Total: byState.Sum(x => x.Count),
            Ongoing: Of(State.Ongoing) - overdue,
            InReview: Of(State.InReview),
            Overdue: overdue,
            Completed: Of(State.Completed),
            Canceled: Of(State.Canceled));
    }

    /// <summary>
    /// Per section, the counts the task list segments show after a click on its card:
    /// the list's own filtered query (department, year, visibility, every level), so a card number is
    /// the segment count it links to.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, AssignmentStateCounts>> GetSectionStateCountsAsync(
        int departmentId, int year, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        var filters = new AssignmentGridFilters { DepartmentId = departmentId, Year = year };
        var now = DateTime.Now;

        // No search term here, so attachment names never come into it.
        var rows = await FilteredListQuery(filters, visibility, _ => false, applyStates: false, allLevels: true)
            .SelectMany(x => x.Sections, (x, c) => new { SectionId = c.Id, x.State, x.DateOfExpectedCompletion })
            .GroupBy(x => x.SectionId)
            .Select(g => new
            {
                SectionId = g.Key,
                Total = g.Count(),
                Ongoing = g.Count(x => x.State == State.Ongoing),
                InReview = g.Count(x => x.State == State.InReview),
                // Same cut-off as the "Overdue" filter and the segment counts.
                Overdue = g.Count(x => x.State == State.Ongoing && x.DateOfExpectedCompletion <= now),
                Completed = g.Count(x => x.State == State.Completed),
                Canceled = g.Count(x => x.State == State.Canceled),
            })
            .ToListAsync(ct);

        return rows.ToDictionary(
            r => r.SectionId,
            r => new AssignmentStateCounts(r.Total, r.Ongoing - r.Overdue, r.InReview, r.Overdue, r.Completed, r.Canceled));
    }

    public async Task<List<Assignment>> GetForExportAsync(
        AssignmentGridFilters filters,
        AssignmentVisibilityContext visibility,
        bool includeSubAssignments,
        IReadOnlyCollection<int>? ids,
        int maxRows,
        CancellationToken ct = default)
    {
        var searchable = await AttachmentNamesSearchableAsync(visibility, filters.Search, ct);
        var query = FilteredListQuery(filters, visibility, searchable);
        if (ids is { Count: > 0 })
            query = query.Where(x => ids.Contains(x.Id));

        var matched = await WithListIncludes(ApplyOrder(query, filters.SortBy, filters.SortDescending))
            .Take(maxRows)
            .ToListAsync(ct);

        if (!includeSubAssignments || matched.Count == 0)
            return matched;

        // IsDescendantOf includes the node itself, so this returns the matched rows' subtrees.
        // Strings parsed in SQL: one JSON parameter however many (a hierarchyid array cannot go as OPENJSON; PERF-03).
        var rootPaths = matched.Select(x => x.HierarchyPath.ToString()).ToArray();
        Expression<Func<Assignment, bool>> inYear = filters.Year is int descendantYear
            ? AssignmentYear.RunsIn(descendantYear, DateTime.Now)
            : _ => true;
        var subtree = await WithListIncludes(context.Assignments
                .Where(inYear)
                .Where(x => rootPaths.Any(root => x.HierarchyPath.IsDescendantOf(HierarchyId.Parse(root))))
                .Where(AssignmentVisibility.VisibleTo(visibility, _ => true)))
            .OrderBy(x => x.HierarchyPath)
            .Take(maxRows * 4)
            .ToListAsync(ct);

        // Each matched row, then its descendants in hierarchy order; every row once.
        var rows = new List<Assignment>();
        var seen = new HashSet<int>();
        foreach (var row in matched)
        {
            if (seen.Add(row.Id))
                rows.Add(row);

            foreach (var descendant in subtree.Where(d => d.Id != row.Id && d.HierarchyPath.IsDescendantOf(row.HierarchyPath)))
            {
                if (seen.Add(descendant.Id))
                    rows.Add(descendant);
            }
        }

        return rows.Take(maxRows).ToList();
    }

    /// <summary>
    /// The list's rows before order and paging, shared by the list, its state counts and its export
    /// so they can never disagree. Top level only, unless the list reaches every level
    /// (<see cref="AssignmentGridFilters.AllLevels"/>) or the caller asks for it (the counts).
    /// </summary>
    private IQueryable<Assignment> FilteredListQuery(
        AssignmentGridFilters filters, AssignmentVisibilityContext visibility,
        Expression<Func<Assignment, bool>> attachmentsSearchable, bool applyStates = true, bool allLevels = false)
    {
        allLevels |= filters.AllLevels;
        var query = context.Assignments.AsNoTracking();
        if (filters.Year is int year)
            query = query.Where(AssignmentYear.RunsIn(year, DateTime.Now));
        query = query.Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(filters.DepartmentId), rootsOnly: !allLevels));
        if (!allLevels)
            query = query.Where(x => x.ParentId == null);

        return ApplyFilters(filters, query, attachmentsSearchable, applyStates);
    }

    /// <summary>What a list row and its export need. No comments or attachments: no row shows them.</summary>
    private static IQueryable<Assignment> WithListIncludes(IQueryable<Assignment> query)
        => query
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.Parent)
            .Include(x => x.Category)
            .Include(x => x.Sections)
            .AsSplitQuery();

    /// <param name="forCounts">
    /// The tiles' counts: every filter but the state, the role and the picks, which the tiles
    /// themselves pick, and no order.
    /// </param>
    private IQueryable<Assignment> ApplyPersonalFilters(
        IQueryable<Assignment> query, PersonalAssignmentsFilter filtersDto,
        Expression<Func<Assignment, bool>> attachmentsSearchable, bool forCounts = false)
    {
        query = query.Where(AssignmentVisibility.InvolvedIn(filtersDto.PersonGuid));
        query = query.Where(AssignmentYear.RunsIn(filtersDto.YearFilter, DateTime.Now));
        if (!filtersDto.IncludeSubAssignments)
            query = query.Where(x => x.ParentId == null);
        query = FilterByCode(filtersDto.CodeSearchValue, query);
        query = FilterByCodePrefix(filtersDto.CodePrefix, query);
        query = FilterByName(filtersDto.NameSearchValue, query);
        if (!forCounts)
            query = FilterByStates(filtersDto.SelectedStates, query);
        query = FilterBySections(filtersDto.SelectedSectionIds, query);
        query = FilterByCategories(filtersDto.SelectedCategoryIds, query);
        query = FilterBySolver(filtersDto.SelectedSolverGuid ?? null, query);
        query = FilterByCoworker(filtersDto.SelectedCoworkerGuid ?? null, query);
        query = FilterByDateCompleted(filtersDto.DateCompletedFrom ?? null, filtersDto.DateCompletedTo ?? null, query);
        query = FilterByDescription(filtersDto.DescriptionSearchValue, query);
        query = FilterBySearch(filtersDto.Search, query, attachmentsSearchable);
        if (filtersDto.SelectedTags != null)
        {
            query = FilterByTags(filtersDto.SelectedTags.ToList(), query);
        }
        query = FilterByTeam(filtersDto.TeamId, query);

        if (forCounts)
            return query;

        if (filtersDto.AssignmentParticipation != null)
        {
            query = FilterByParticipation(filtersDto, query);
        }
        query = FilterByPicks(filtersDto.Picks, filtersDto.PersonGuid, query);

        return ApplyOrder(query, filtersDto.SortBy, filtersDto.SortDescending);
    }
    private IQueryable<Assignment> ApplyOrder(
        IQueryable<Assignment> query,
        ListAssignmentsSortField? sortBy = null,
        bool descending = false)
    {
        if (sortBy is null)
            return query.OrderByDescending(x => x.AssignmentDepartments.Count).ThenBy(x => x.Code);

        IOrderedQueryable<Assignment> ordered = sortBy switch
        {
            ListAssignmentsSortField.Name =>
                descending ? query.OrderByDescending(x => x.Name) : query.OrderBy(x => x.Name),
            ListAssignmentsSortField.DateStarted =>
                descending ? query.OrderByDescending(x => x.DateStarted) : query.OrderBy(x => x.DateStarted),
            ListAssignmentsSortField.DateOfExpectedCompletion =>
                descending ? query.OrderByDescending(x => x.DateOfExpectedCompletion) : query.OrderBy(x => x.DateOfExpectedCompletion),
            ListAssignmentsSortField.PercentFinished =>
                descending ? query.OrderByDescending(x => x.PercentFinished) : query.OrderBy(x => x.PercentFinished),
            ListAssignmentsSortField.State =>
                descending ? query.OrderByDescending(x => x.State) : query.OrderBy(x => x.State),
            _ => descending ? query.OrderByDescending(x => x.Code) : query.OrderBy(x => x.Code),
        };

        return ordered.ThenBy(x => x.Code);
    }

    private IQueryable<Assignment> ApplyFilters(
        AssignmentGridFilters filters, IQueryable<Assignment> query,
        Expression<Func<Assignment, bool>> attachmentsSearchable, bool applyStates = true)
    {
        query = FilterBySearch(filters.Search, query, attachmentsSearchable);
        query = FilterByCodePrefix(filters.CodePrefix, query);
        query = FilterByName(filters.Name, query);
        if (applyStates)
            query = FilterByStates(filters.States, query);
        query = FilterBySections(filters.Sections, query);
        query = FilterByCategories(filters.Categories, query);
        query = FilterBySolver(filters.Solver, query);
        query = FilterByCoworker(filters.Coworker, query);
        query = FilterByDateCompleted(filters.DateCompletedFrom, filters.DateCompletedTo, query);
        query = FilterByDescription(filters.Description, query);
        query = FilterByTags(filters.TagIds, query);
        query = FilterByTeam(filters.TeamId, query);

        return query;
    }

    /// <summary>
    /// One term against name, number, description and the names of live, visible attachments, any
    /// of them. Text compares accent- and case-insensitively ("cafe" finds "Café"); the
    /// number ignores spaces, so "26 014" and "26014" both match. People are not searched: the
    /// Solver and Coworker filters cover them.
    /// <para>
    /// The collation is Latin1_General_100_CI_AI on purpose: a language collation such as Czech_CI_AI
    /// treats some accented letters (č, ř, š, ž) as letters of their own, so the accent would block a match.
    /// </para>
    /// </summary>
    private const string SearchCollation = "Latin1_General_100_CI_AI";

    private static IQueryable<Assignment> FilterBySearch(
        string? search, IQueryable<Assignment> query, Expression<Func<Assignment, bool>> attachmentsSearchable)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = search.Trim();
        var code = term.PrepareForComparison();

        Expression<Func<Assignment, bool>> nameCodeOrDescription = x =>
            EF.Functions.Collate(x.Name, SearchCollation).Contains(term) ||
            x.Code.Replace(" ", "").Contains(code) ||
            EF.Functions.Collate(x.Description, SearchCollation).Contains(term);
        Expression<Func<Assignment, bool>> attachmentName = x =>
            x.Attachments.Any(a => a.DateDeleted == null && !a.IsHidden
                                   && EF.Functions.Collate(a.Name, SearchCollation).Contains(term));

        // File names count only for the tasks whose attachments the reader may open (SEC-18).
        return query.Where(nameCodeOrDescription.Or(attachmentName.And(attachmentsSearchable)));
    }

    /// <summary>
    /// Which rows' attachment names the viewer may search: a safe
    /// subset of the attachment-read rule, never more and sometimes less. Super-admin; admin of the
    /// task's primary department; or involved (creator, Responsible, participant, a deputy of those) or the own
    /// position holder, in the task or an ancestor. Nothing is loaded when there is no search term, and a
    /// null <paramref name="visibility"/> (a caller with no reader) searches no file names.
    /// </summary>
    private async Task<Expression<Func<Assignment, bool>>> AttachmentNamesSearchableAsync(
        AssignmentVisibilityContext? visibility, string? search, CancellationToken ct = default)
    {
        if (visibility is null || string.IsNullOrWhiteSpace(search))
            return _ => false;

        var viewer = visibility.Viewer;
        if (viewer.IsSuperAdmin)
            return _ => true;

        var guid = viewer.UserGuid;
        if (guid == Guid.Empty)
            return _ => false;

        var adminDepartments = await context.Departments.AsNoTracking()
            .Where(u => u.Admins.Any(a => a.GUID == guid))
            .Select(u => u.Id)
            .ToListAsync(ct);

        var roots = AssignmentVisibilityContext.ToMinimalRoots(await context.Assignments.AsNoTracking()
            .Where(AssignmentVisibility.InvolvedInOrDeputyOf(guid).Or(AssignmentVisibility.FunctionHolderOf(guid)))
            .Select(a => a.HierarchyPath)
            .ToListAsync(ct)).Select(p => p.ToString()).ToArray(); // strings parsed in SQL (PERF-03)

        return x => adminDepartments.Contains(x.PrimaryDepartmentId) || roots.Any(r => x.HierarchyPath.IsDescendantOf(HierarchyId.Parse(r)));
    }

    /// <summary>
    /// "Task number": a prefix of the number after its department-code group, spaces ignored — the stored
    /// "4000 26 111 002" is matched as "26111002", so "26111" finds 26 111 and its subtree and
    /// never "4000 25 261 110". A trailing "*" is the same as none.
    /// </summary>
    private static IQueryable<Assignment> FilterByCodePrefix(string? prefix, IQueryable<Assignment> query)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            return query;

        var value = prefix.PrepareForComparison().TrimEnd('*');
        if (value.Length == 0)
            return query;

        return query.Where(x => x.Code.Substring(x.Code.IndexOf(" ") + 1).Replace(" ", "").StartsWith(value));
    }

    /// <summary>
    /// "Team": a current member is Solver or Coworker. Who may use
    /// the team is checked before (TeamFilterAccessBehavior).
    /// </summary>
    private IQueryable<Assignment> FilterByTeam(int? teamId, IQueryable<Assignment> query)
    {
        if (teamId is null)
            return query;

        var members = context.TeamMembers.Where(m => m.TeamId == teamId).Select(m => m.PersonGuid);
        return query.Where(a => a.AssignmentPeople.Any(p =>
            (p.Relationship == Relationship.Solver || p.Relationship == Relationship.Coworker) && members.Contains(p.PersonGuid)));
    }

    private IQueryable<Assignment> FilterByTags(List<int> tagIds, IQueryable<Assignment> query)
    {
        if (tagIds.Count == 0)
            return query;

        query = query
            .Where(a => a.Tags.Any(tag => tagIds.Contains(tag.Id)));

        return query;
    }

    private IQueryable<Assignment> FilterByDescription(string? description, IQueryable<Assignment> query)
    {
        if (string.IsNullOrEmpty(description))
            return query;

        query = query
            .Where(a => EF.Functions.Collate(a.Description, "Latin1_General_100_CI_AS").Contains(description));

        return query;
    }

    private IQueryable<Assignment> FilterByDateCompleted(DateTime? dateCompletedFrom, DateTime? dateCompletedTo, IQueryable<Assignment> query)
    {
        if (dateCompletedFrom.HasValue)
        {
            query = query.Where(x => x.DateOfExpectedCompletion.Date >= dateCompletedFrom.Value.Date);
        }

        if (dateCompletedTo.HasValue)
        {
            query = query.Where(x => x.DateOfExpectedCompletion.Date <= dateCompletedTo.Value.Date);
        }

        return query;
    }

    private IQueryable<Assignment> FilterByCoworker(string? selectedCoworker, IQueryable<Assignment> query)
    {
        if (selectedCoworker is not null)
        {
            query = query.Where(x => x.AssignmentPeople.Any(person => person.Relationship == Relationship.Coworker && person.PersonGuid == new Guid(selectedCoworker)));
        }
        return query;
    }

    private IQueryable<Assignment> FilterBySolver(string? selectedSolver, IQueryable<Assignment> query)
    {
        if (selectedSolver is not null)
        {
            query = query.Where(x => x.AssignmentPeople.Any(person => person.Relationship == Relationship.Solver && person.PersonGuid == new Guid(selectedSolver)));
        }
        return query;
    }

    private IQueryable<Assignment> FilterByCategories(List<int>? selectedCategories, IQueryable<Assignment> query)
    {
        if (selectedCategories is null || selectedCategories.Count == 0)
            return query;

        query = query.Where(x => x.CategoryId != null && selectedCategories.Contains(x.CategoryId.Value));
        return query;
    }

    private IQueryable<Assignment> FilterBySections(List<int>? selectedSections, IQueryable<Assignment> query)
    {
        if (selectedSections is null || selectedSections.Count == 0)
            return query;

        query = query.Where(x => x.Sections.Any(section => selectedSections.Contains(section.Id)));
        return query;
    }

    private IQueryable<Assignment> FilterByStates(List<ListAssignmentsRequestState>? selectedStates, IQueryable<Assignment> query)
    {
        if (selectedStates is null || selectedStates.Count == 0)
            return query;

        // Ongoing = ongoing and not yet past its deadline; Overdue = ongoing and past it.
        // Disjoint, so the segments add up.
        var concreteStates = selectedStates
            .Where(s => s != ListAssignmentsRequestState.Overdue && s != ListAssignmentsRequestState.Ongoing)
            .Select(s => (State)s)
            .ToList();
        var includeOngoing = selectedStates.Contains(ListAssignmentsRequestState.Ongoing);
        var includeOverdue = selectedStates.Contains(ListAssignmentsRequestState.Overdue);
        var now = DateTime.Now;

        query = query.Where(x =>
            concreteStates.Contains(x.State) ||
            (includeOngoing && x.State == State.Ongoing && x.DateOfExpectedCompletion > now) ||
            (includeOverdue && x.State == State.Ongoing && x.DateOfExpectedCompletion <= now));

        return query;
    }

    private IQueryable<Assignment> FilterByName(string nameSearchValue, IQueryable<Assignment> query)
    {
        if (nameSearchValue != "_")
        {
            query = query.Where(x => x.Name.ToLower().Contains(nameSearchValue.ToLower()));
        }
        return query;
    }

    private IQueryable<Assignment> FilterByCode(string codeSearchValue, IQueryable<Assignment> query)
    {
        if (codeSearchValue != "_")
        {
            var value = codeSearchValue.PrepareForComparison();
            query = query.Where(x => x.Code.ToString().Contains(value));
        }
        return query;
    }

    private IQueryable<Assignment> FilterByParticipation(PersonalAssignmentsFilter filtersDto, IQueryable<Assignment> query)
        => query.Where(InRole(filtersDto.AssignmentParticipation!.Value, filtersDto.PersonGuid));

    /// <summary>Personal tiles: a row in any of the picked roles and states (OR); no picks, every row.</summary>
    private static IQueryable<Assignment> FilterByPicks(List<PersonalPick>? picks, Guid personGuid, IQueryable<Assignment> query)
    {
        if (picks is not { Count: > 0 } || picks.Any(p => p.Participation is null && p.State is null))
            return query;

        var now = DateTime.Now;
        Expression<Func<Assignment, bool>>? any = null;
        foreach (var pick in picks)
        {
            var match = pick switch
            {
                { Participation: { } role, State: { } state } => InRole(role, personGuid).And(InState(state, now)),
                { Participation: { } role } => InRole(role, personGuid),
                _ => InState(pick.State!.Value, now),
            };
            any = any is null ? match : any.Or(match);
        }

        return query.Where(any!);
    }

    private static Expression<Func<Assignment, bool>> InRole(AssignmentParticipation role, Guid personGuid) => role switch
    {
        AssignmentParticipation.Informed => x => x.AssignmentPeople.Any(ap => ap.Relationship == Relationship.Informed && ap.PersonGuid == personGuid),
        AssignmentParticipation.Coworking => x => x.AssignmentPeople.Any(ap => ap.Relationship == Relationship.Coworker && ap.PersonGuid == personGuid),
        AssignmentParticipation.Responsible => x => x.AssignmentPeople.Any(ap => ap.Relationship == Relationship.Solver && ap.PersonGuid == personGuid),
        AssignmentParticipation.Created => x => x.CreatedByGuid == personGuid,
        AssignmentParticipation.Owner => x => x.ResponsibleGuid == personGuid,
        _ => _ => true, // an unknown role filters nothing, as it always did
    };

    /// <summary>One list state, with the same Ongoing / Overdue cut-off as <see cref="FilterByStates"/>.</summary>
    private static Expression<Func<Assignment, bool>> InState(ListAssignmentsRequestState state, DateTime now) => state switch
    {
        ListAssignmentsRequestState.Ongoing => x => x.State == State.Ongoing && x.DateOfExpectedCompletion > now,
        ListAssignmentsRequestState.Overdue => x => x.State == State.Ongoing && x.DateOfExpectedCompletion <= now,
        _ => x => x.State == (State)state,
    };

    public async Task<IEnumerable<Assignment>> GetPrimaryByYearAsync(
        int year, int departmentId, AssignmentVisibilityContext visibility)
    {
        var results = await context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.UsedReservations)
            .Where(x => x.ParentId == null && x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
            .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId), rootsOnly: true))
            .OrderBy(x => x.Code)
            .ToListAsync();

        return results;
    }

    public async Task<List<PersonWorkRow>> GetResponsibleWorkAsync(
        IReadOnlyCollection<Guid> responsibleGuids, DateTime closedSince, AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default)
    {
        var guids = responsibleGuids.ToArray();

        return await context.Assignments
            .AsNoTracking()
            .Where(x => guids.Contains(x.ResponsibleGuid)
                        && (x.State == State.Ongoing
                            || x.State == State.InReview
                            || (x.State == State.Completed && x.DateClosed != null && x.DateClosed >= closedSince)))
            .Where(AssignmentVisibility.VisibleTo(visibility, departmentId is null ? null : AssignmentVisibility.InDepartment(departmentId.Value)))
            .Select(x => new PersonWorkRow(x.ResponsibleGuid, x.State, x.DateStarted, x.DateOfExpectedCompletion, x.DateClosed))
            .ToListAsync(ct);
    }

    public async Task<int> CountOngoingCreatedAsync(Guid personGuid, DateTime now, AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default)
        => await context.Assignments
            .AsNoTracking()
            .Where(x => x.CreatedByGuid == personGuid && x.State == State.Ongoing && x.DateOfExpectedCompletion > now)
            .Where(AssignmentVisibility.VisibleTo(visibility, departmentId is null ? null : AssignmentVisibility.InDepartment(departmentId.Value)))
            .CountAsync(ct);

    public async Task<PersonAssignmentPage> GetPersonInvolvementAsync(
        Guid personGuid, PersonRole? role, PersonWorkStatus status, int skip, int take, DateTime now,
        AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default)
    {
        var guid = personGuid;
        var visible = context.Assignments
            .AsNoTracking()
            .Where(AssignmentVisibility.InvolvedIn(guid))
            .Where(AssignmentVisibility.VisibleTo(visibility, departmentId is null ? null : AssignmentVisibility.InDepartment(departmentId.Value)));

        visible = status switch
        {
            PersonWorkStatus.Ongoing => visible.Where(x => x.State == State.Ongoing && x.DateOfExpectedCompletion > now),
            PersonWorkStatus.InReview => visible.Where(x => x.State == State.InReview),
            PersonWorkStatus.Overdue => visible.Where(x => x.State == State.Ongoing && x.DateOfExpectedCompletion <= now),
            PersonWorkStatus.Completed => visible.Where(x => x.State == State.Completed),
            PersonWorkStatus.Canceled => visible.Where(x => x.State == State.Canceled),
            _ => visible
        };

        var roleCounts = new Dictionary<PersonRole, int>();
        foreach (var r in Enum.GetValues<PersonRole>())
            roleCounts[r] = await visible.Where(RolePredicate(r, guid)).CountAsync(ct);

        var filtered = role is null ? visible : visible.Where(RolePredicate(role.Value, guid));
        var total = await filtered.CountAsync(ct);

        var ordered = status is PersonWorkStatus.Ongoing or PersonWorkStatus.InReview or PersonWorkStatus.Overdue
            ? filtered.OrderBy(x => x.DateOfExpectedCompletion).ThenBy(x => x.Id)
            : filtered.OrderByDescending(x => x.DateOfExpectedCompletion).ThenByDescending(x => x.Id);

        var rows = await ordered
            .Skip(skip)
            .Take(take)
            .Select(x => new
            {
                x.Id, x.Code, x.Name, x.State, x.DateStarted, x.DateOfExpectedCompletion, x.DateClosed,
                x.PercentFinished, IsLocked = x.LockedAtUtc != null,
                CanceledByAncestor = x.CanceledByAncestorId != null,
                Created = x.CreatedByGuid == guid,
                Responsible = x.ResponsibleGuid == guid,
                Solver = x.AssignmentPeople.Any(p => p.PersonGuid == guid && p.Relationship == Relationship.Solver),
                Coworker = x.AssignmentPeople.Any(p => p.PersonGuid == guid && p.Relationship == Relationship.Coworker),
                Informed = x.AssignmentPeople.Any(p => p.PersonGuid == guid && p.Relationship == Relationship.Informed)
            })
            .ToListAsync(ct);

        var items = rows.Select(x =>
        {
            var roles = new List<PersonRole>();
            if (x.Created) roles.Add(PersonRole.Created);
            if (x.Responsible) roles.Add(PersonRole.Responsible);
            if (x.Solver) roles.Add(PersonRole.Solver);
            if (x.Coworker) roles.Add(PersonRole.Coworker);
            if (x.Informed) roles.Add(PersonRole.Informed);

            return new PersonAssignmentRow(x.Id, x.Code, x.Name, x.State, x.DateStarted,
                x.DateOfExpectedCompletion, x.DateClosed, x.PercentFinished, x.IsLocked, roles, x.CanceledByAncestor);
        }).ToList();

        return new PersonAssignmentPage(items, total, roleCounts);
    }

    private static System.Linq.Expressions.Expression<Func<Assignment, bool>> RolePredicate(PersonRole role, Guid guid)
        => role switch
        {
            PersonRole.Created => a => a.CreatedByGuid == guid,
            PersonRole.Responsible => a => a.ResponsibleGuid == guid,
            PersonRole.Solver => a => a.AssignmentPeople.Any(p => p.PersonGuid == guid && p.Relationship == Relationship.Solver),
            PersonRole.Coworker => a => a.AssignmentPeople.Any(p => p.PersonGuid == guid && p.Relationship == Relationship.Coworker),
            _ => a => a.AssignmentPeople.Any(p => p.PersonGuid == guid && p.Relationship == Relationship.Informed)
        };

    public Task<GetPersonalAssignmentsCountsResponse> GetPersonalAssignmentsCountsAsync(Guid personGuid, int? year = null)
    {
        Expression<Func<Assignment, bool>> inYear = year is int y ? AssignmentYear.RunsIn(y, DateTime.Now) : _ => true;
        return CountByRoleAndStateAsync(
            context.Assignments.AsNoTracking()
                .Where(inYear)
                .Where(AssignmentVisibility.InvolvedIn(personGuid)),
            personGuid);
    }

    public async Task<GetPersonalAssignmentsCountsResponse> GetPersonalAssignmentsCountsAsync(
        PersonalAssignmentsFilter filter, AssignmentVisibilityContext? visibility = null)
    {
        var searchable = await AttachmentNamesSearchableAsync(visibility, filter.Search);
        return await CountByRoleAndStateAsync(
            ApplyPersonalFilters(context.Assignments.AsNoTracking(), filter, searchable, forCounts: true), filter.PersonGuid);
    }

    private async Task<GetPersonalAssignmentsCountsResponse> CountByRoleAndStateAsync(IQueryable<Assignment> involved, Guid personGuid)
    {
        var dateToday = DateTime.Now;
        // Only the person's assignments are read (AssignmentVisibility.InvolvedIn: creator,
        // responsible or any relationship, the personal list's "all roles" rule), one row each
        // with its roles, and counted here. The old single grouped query scanned every assignment
        // of the year with ~30 EXISTS per row: 1.4 s for one user, SQL timeouts at 300 (load test
        // 2026-11-04).
        var rows = await involved
            .Select(x => new
            {
                x.State,
                Late = x.DateOfExpectedCompletion <= dateToday,
                Created = x.CreatedByGuid == personGuid,
                Owner = x.ResponsibleGuid == personGuid,
                Solver = x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid && ap.Relationship == Relationship.Solver),
                Coworker = x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid && ap.Relationship == Relationship.Coworker),
                Informed = x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid && ap.Relationship == Relationship.Informed)
            })
            .ToListAsync();

        var all = rows.Select(x => (x.State, x.Late)).ToList();
        var informed = rows.Where(x => x.Informed).Select(x => (x.State, x.Late)).ToList();
        var coworking = rows.Where(x => x.Coworker).Select(x => (x.State, x.Late)).ToList();
        var solving = rows.Where(x => x.Solver).Select(x => (x.State, x.Late)).ToList();
        var created = rows.Where(x => x.Created).Select(x => (x.State, x.Late)).ToList();
        var owned = rows.Where(x => x.Owner).Select(x => (x.State, x.Late)).ToList();

        // Ongoing is ongoing and not yet late; Overdue is ongoing and late.
        static int Of(List<(State State, bool Late)> g, State state) => g.Count(x => x.State == state);
        static int Ongoing(List<(State State, bool Late)> g) => g.Count(x => x.State == State.Ongoing && !x.Late);
        static int Overdue(List<(State State, bool Late)> g) => g.Count(x => x.State == State.Ongoing && x.Late);

        return new GetPersonalAssignmentsCountsResponse
        {
            TotalCount = all.Count,
            TotalCompleted = Of(all, State.Completed),
            TotalOngoing = Ongoing(all),
            TotalOverdue = Overdue(all),
            TotalCanceled = Of(all, State.Canceled),
            TotalInReview = Of(all, State.InReview),
            InformedTotalCount = informed.Count,
            InformedCompletedCount = Of(informed, State.Completed),
            InformedOngoingCount = Ongoing(informed),
            InformedOverdueCount = Overdue(informed),
            InformedCanceledCount = Of(informed, State.Canceled),
            InformedInReviewCount = Of(informed, State.InReview),
            CoworkingTotalCount = coworking.Count,
            CoworkingCompletedCount = Of(coworking, State.Completed),
            CoworkingOngoingCount = Ongoing(coworking),
            CoworkingOverdueCount = Overdue(coworking),
            CoworkingCanceledCount = Of(coworking, State.Canceled),
            CoworkingInReviewCount = Of(coworking, State.InReview),
            ResponsibleTotalCount = solving.Count,
            ResponsibleCompletedCount = Of(solving, State.Completed),
            ResponsibleOngoingCount = Ongoing(solving),
            ResponsibleOverdueCount = Overdue(solving),
            ResponsibleCanceledCount = Of(solving, State.Canceled),
            ResponsibleInReviewCount = Of(solving, State.InReview),
            CreatedTotalCount = created.Count,
            CreatedCompletedCount = Of(created, State.Completed),
            CreatedOngoingCount = Ongoing(created),
            CreatedOverdueCount = Overdue(created),
            CreatedCanceledCount = Of(created, State.Canceled),
            CreatedInReviewCount = Of(created, State.InReview),
            OwnerTotalCount = owned.Count,
            OwnerCompletedCount = Of(owned, State.Completed),
            OwnerOngoingCount = Ongoing(owned),
            OwnerOverdueCount = Overdue(owned),
            OwnerCanceledCount = Of(owned, State.Canceled),
            OwnerInReviewCount = Of(owned, State.InReview),
        };
    }
    public async Task<bool> AnySubordinatesAsync(int id, AssignmentVisibilityContext visibility)
    {
        var query = context.Assignments
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .AsQueryable();

        return await query.AnyAsync(x => x.ParentId == id && x.State == State.Ongoing);
    }

    public async Task<int> CountPrimaryByYearAsync(int year, int departmentId, AssignmentVisibilityContext visibility)
        => await context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Where(x => x.Parent == null && x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
            .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId), rootsOnly: true))
            .CountAsync();

    public async Task<int> CountSubordinates(int id, AssignmentVisibilityContext visibility)
        => await context.Assignments
            .Where(x => x.ParentId == id)
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .CountAsync();

    /// <summary>
    /// Tasks of the year completed in each month of that same calendar year: a 2026 task closed in
    /// January 2027 is not January of the 2026 chart.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, int>> GetMonthlyCompletionCountsAsync(
        int departmentId, int year, AssignmentVisibilityContext visibility)
    {
        var grouped = await context.Assignments
            .Where(x => x.Year == year
                        && x.AssignmentDepartments.Any(u => u.DepartmentId == departmentId)
                        && x.State == State.Completed
                        && x.DateClosed != null
                        && x.DateClosed.Value.Year == year)
            .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId)))
            .GroupBy(x => x.DateClosed!.Value.Month)
            .Select(g => new { Month = g.Key, Count = g.Count() })
            .ToListAsync();

        return grouped.ToDictionary(g => g.Month, g => g.Count);
    }

    /// <summary>
    /// Tasks of the year created in each month of that calendar year, every level, the same department
    /// and visibility as the completion counts. Year-transfer copies are not new work, so they
    /// don't count.
    /// </summary>
    public async Task<IReadOnlyDictionary<int, int>> GetMonthlyCreationCountsAsync(
        int departmentId, int year, AssignmentVisibilityContext visibility)
    {
        var grouped = await context.Assignments
            .Where(x => x.Year == year
                        && x.AssignmentDepartments.Any(u => u.DepartmentId == departmentId)
                        && x.TransferedFromId == null
                        && x.DateCreated.Year == year)
            .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId)))
            .GroupBy(x => x.DateCreated.Month)
            .Select(g => new { Month = g.Key, Count = g.Count() })
            .ToListAsync();

        return grouped.ToDictionary(g => g.Month, g => g.Count);
    }

    public async Task<Assignment> GetByIdAsync(int id)
    {
        var query = context.Assignments
            .AsTracking()
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.CreatedBy)
            .Include(x => x.Responsible)
            .Include(x => x.TransferedFrom)
            .AsQueryable();

        // KeyNotFoundException is what the API maps to 404; SingleAsync's InvalidOperationException was a 500.
        return await query.SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException($"Assignment {id} was not found.");
    }

    public async Task<Assignment?> TryGetByIdAsync(int id)
    {
        return await context.Assignments
            .AsTracking()
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.CreatedBy)
            .Include(x => x.TransferedFrom)
            .SingleOrDefaultAsync(x => x.Id == id);
    }

    public async Task<Assignment> GetByIdWithIncludesAsync(int id)
    {
        var query = context.Assignments
                .AsTracking()
                .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
                .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department).ThenInclude(x => x.Admins)
                .Include(x => x.Parent)
                .Include(x => x.Category)
                .Include(x => x.Sections)
                .Include(x => x.Tags)
                .Include(x => x.Position)
                // Read by every notification that honours the per-user switches.
                .Include(x => x.NotificationSettings)
                // One query per collection: the cost is the sum of their sizes, not the product (PERF-01).
                // Comments, Attachments, UsedReservations and TransferedFrom are not read by any caller.
                .AsSplitQuery();

        // KeyNotFoundException is what the API maps to 404; SingleAsync's InvalidOperationException was a 500.
        return await query.SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException($"Assignment {id} was not found.");
    }

    public async Task AddAsync(Assignment sender)
    {
        await context.Assignments.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    public Task UpdateAsync(Assignment sender)
    {
        if (context.Entry(sender).State == EntityState.Detached)
        {
            context.Assignments.Attach(sender);
        }

        return Task.CompletedTask;
    }

    public void UpdateWithoutSave(Assignment sender) => context.Assignments.Update(sender);

    public async Task SaveChangesAsync()
    {
        await context.SaveChangesAsync();
    }

    public async Task<IEnumerable<int>> GetActiveYearsAsync(int departmentId, AssignmentVisibilityContext visibility)
        => await context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Where(x => x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
            .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId)))
            .Select(x => x.Year)
            .Distinct()
            .ToListAsync();

    public async Task<int> CountSecondaryByYearAsync(int year, int departmentId, AssignmentVisibilityContext visibility)
    {
        var count = await context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Where(x => x.Parent != null && x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
            .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId)))
            .CountAsync();

        return count;
    }

    public async Task<int> CountYearsLateAssignmentsAsync(int year, int departmentId, AssignmentVisibilityContext visibility, int sectionId = 0)
    {
        var query = context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            // Overdue as the task list counts it (FilterByStates): ongoing, deadline <= now.
            .Where(x => x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId) && x.DateOfExpectedCompletion <= DateTime.Now && x.State == State.Ongoing)
            .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId)))
            .AsQueryable();

        if (sectionId != 0)
        {
            query = query.Where(x => x.Sections.Any(y => y.Id == sectionId));
        }

        return await query.CountAsync();
    }

    public async Task<IEnumerable<Assignment>> GetFullHierarchyList(Assignment root)
    {
        var hierarchy = await context.Assignments
            .Include(x => x.AssignmentPeople)
            .Where(x => x.HierarchyPath.IsDescendantOf(root.HierarchyPath))
            .ToListAsync();

        return hierarchy;
    }

    public async Task<Assignment> GetAssignmentsPrimaryAssignmentAsync(int id)
    {
        var ass = await GetByIdAsync(id);
        var root = await context.Assignments
            .Include(x => x.AssignmentPeople)
            .Where(x => x.ParentId == null)
            .SingleOrDefaultAsync(x =>
                ass.HierarchyPath.IsDescendantOf(x.HierarchyPath));

        return root ?? throw new ArgumentNullException(nameof(root));
    }

    public async Task<int> GetFirstUnusedPrimaryNumberAsync(int year, int departmentId, IReadOnlyCollection<int>? alsoTaken = null)
    {
        // Taken = live codes "{department} {yy} N" (not "roots whose primary department is this one": a transferred
        // root keeps its code under another department) plus this year's reservations of the department.
        var departmentCode = await context.Departments.Where(u => u.Id == departmentId).Select(u => u.Code).SingleAsync();
        var taken = (await GetNumbersUnderCodeAsync($"{departmentCode} {year.ToString()[^2..]}")).ToHashSet();
        taken.UnionWith((await context.ReservedNumbers
            .Where(x => x.DepartmentId == departmentId && x.Year == year)
            .Select(x => x.Number)
            .ToListAsync()).Select(n => (int)n));
        if (alsoTaken is not null)
            taken.UnionWith(alsoTaken);

        for (var i = 1; i < 1000; i++)
            if (!taken.Contains(i))
                return i;

        throw new AssignmentNumbersExhaustedException(departmentCode, year);
    }

    public async Task<List<int>> GetNumbersUnderCodeAsync(string code)
    {
        var prefix = code + " ";
        var codes = await context.Assignments
            .Where(x => x.Code.StartsWith(prefix))
            .Select(x => x.Code)
            .ToListAsync();

        return codes
            .Select(c => c[prefix.Length..])
            .Where(rest => !rest.Contains(' '))
            .Select(rest => int.TryParse(rest, out var n) ? n : 0)
            .Where(n => n > 0)
            .ToList();
    }

    public async Task UpdateRangeAsync(IEnumerable<Assignment> assignments)
    {
        await context.Assignments.AddRangeAsync(assignments);
        await context.SaveChangesAsync();
    }

    public async Task AddRangeAsync(IEnumerable<Assignment> assignments)
    {
        context.Assignments.UpdateRange(assignments);
        await context.SaveChangesAsync();
    }

    public async Task<IEnumerable<Assignment>> SearchPrimaryByCode(
        string searchString, int amount, AssignmentVisibilityContext visibility)
    {
        return await context.Assignments
            .AsNoTracking()
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Where(x => x.Code.Trim().Contains(searchString.Trim()) && x.ParentId == null)
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true, rootsOnly: true))
            .OrderBy(x => x.Code)
            .Take(amount)
            .ToListAsync();
    }

    public async Task<Assignment?> GetTransferredCopyAsync(int originId, CancellationToken ct = default)
        => await context.Assignments
            .Where(x => x.TransferedFromId == originId)
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);

    public async Task AddWithoutSaveAsync(Assignment sender) => await context.Assignments.AddAsync(sender);

    public async Task<List<int>> GetAllIdsAsync()
        => await context.Assignments.Select(a => a.Id).ToListAsync();

    public async Task<int[]> GetAllIdsAsync(CancellationToken ct = default)
        => await context.Assignments.Select(x => x.Id).ToArrayAsync(ct);

    public async Task<Assignment?> GetLastRootDirectDescendantAsync()
    {
        var lastDirectDescendant = await context.Assignments
            .IgnoreQueryFilters()
            .Where(x => x.ParentId == null)
            .OrderBy(x => x.HierarchyPath)
            .LastOrDefaultAsync();

        return lastDirectDescendant;
    }

    public Task<AssignmentSchedule?> GetScheduleAsync(int id)
        => context.Assignments.AsNoTracking()
            .Where(x => x.Id == id && x.DeletedAtUtc == null)
            .Select(x => new AssignmentSchedule(x.Id, x.ParentId, x.Code, x.DateStarted, x.DateOfExpectedCompletion))
            .FirstOrDefaultAsync();

    public Task<List<AssignmentSchedule>> GetChildSchedulesAsync(int parentId)
        => context.Assignments.AsNoTracking()
            .Where(x => x.ParentId == parentId && x.DeletedAtUtc == null)
            .Select(x => new AssignmentSchedule(x.Id, x.ParentId, x.Code, x.DateStarted, x.DateOfExpectedCompletion))
            .ToListAsync();

    public async Task<Guid?> GetSolverGuidAsync(int id)
        => await context.AssignmentPeople.AsNoTracking()
            .Where(x => x.AssignmentId == id && x.Relationship == Relationship.Solver)
            .OrderBy(x => x.PersonGuid)
            .Select(x => (Guid?)x.PersonGuid)
            .FirstOrDefaultAsync();

    public Task<List<int>> GetChildIdsOwnedByAsync(int parentId, Guid ownerGuid)
        => context.Assignments.AsNoTracking()
            .Where(x => x.ParentId == parentId && x.DeletedAtUtc == null && x.ResponsibleGuid == ownerGuid)
            .OrderBy(x => x.HierarchyPath)
            .Select(x => x.Id)
            .ToListAsync();

    public async Task<Assignment?> GetLastChildByIdAsync(int parentId)
    {
        _ = await GetByIdAsync(parentId); // throws when the parent does not exist
        var lastDirectDescendant = await context.Assignments
            .IgnoreQueryFilters()
            .Where(x => x.ParentId == parentId)
            .OrderBy(x => x.HierarchyPath)
            .LastOrDefaultAsync();

        return lastDirectDescendant;
    }

    public async Task<Assignment?> GetSuperiorAsync(HierarchyId hierarchyPath)
    {
        var result = await context.Assignments.SingleOrDefaultAsync(x => x.HierarchyPath == hierarchyPath.GetAncestor(1));

        return result;
    }

    public async Task<List<PinnedAssignmentProjection>> GetPinnedAssignmentsAsync(
        Guid guid, AssignmentVisibilityContext visibility)
    {
        var visible = context.Assignments
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(a => a.Id);

        return await context.People
            .Where(p => p.GUID == guid)
            .SelectMany(p => p.PinnedAssignments)
            .Where(x => visible.Contains(x.Id))
            .Select(x => new PinnedAssignmentProjection { Id = x.Id, Name = x.Name })
            .ToListAsync();
    }

    public async Task<bool> IsPinnedByAsync(string userId, int assignmentId)
    {
        return await context.People
            .Include(p => p.PinnedAssignments)
            .Where(p => p.GUID == new Guid(userId))
            .AnyAsync(p => p.PinnedAssignments.Select(x => x.Id).Contains(assignmentId));
    }

    public Task<bool> IsVisibleAsync(int id, AssignmentVisibilityContext visibility)
        => context.Assignments
            .Where(x => x.Id == id)
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .AnyAsync();

    public async Task<HashSet<int>> GetVisibleIdsAsync(
        IReadOnlyCollection<int> ids, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        if (ids.Count == 0) return [];
        var list = ids.Distinct().ToList();
        return (await context.Assignments.AsNoTracking()
            .Where(a => list.Contains(a.Id))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(a => a.Id)
            .ToListAsync(ct)).ToHashSet();
    }

    public async Task<(IReadOnlySet<string> Children, IReadOnlySet<string> Ancestors)> HiddenRelatedCodesAsync(
        int assignmentId, IReadOnlyCollection<string> childCodes, IReadOnlyCollection<string> ancestorCodes,
        AssignmentVisibilityContext visibility)
    {
        var all = context.Assignments.IgnoreQueryFilters().AsNoTracking();

        // The request's lock roots leave deleted tasks out; a deleted locked sub-task must stay
        // unnamed, so here its lock counts too.
        if (!visibility.Viewer.BypassesLocks)
        {
            var lockRoots = await all.Where(a => a.LockedAtUtc != null).Select(a => a.HierarchyPath).ToListAsync();
            visibility = visibility with { LockRootPaths = AssignmentVisibilityContext.ToMinimalRoots(lockRoots) };
        }

        var visibleIds = all.Where(AssignmentVisibility.VisibleTo(visibility, _ => true)).Select(a => a.Id);

        var children = new HashSet<string>();
        if (childCodes.Count > 0)
        {
            var codes = childCodes.ToList();
            children.UnionWith(await all
                .Where(a => a.ParentId == assignmentId && codes.Contains(a.Code) && !visibleIds.Contains(a.Id))
                .Select(a => a.Code)
                .ToListAsync());
        }

        var ancestors = new HashSet<string>();
        if (ancestorCodes.Count > 0)
        {
            var path = await all.Where(a => a.Id == assignmentId).Select(a => a.HierarchyPath).SingleAsync();
            var codes = ancestorCodes.ToList();
            var ancestorPaths = PathAndAncestors(path, includeSelf: false);
            ancestors.UnionWith(await all
                .Where(a => a.Id != assignmentId && ancestorPaths.Contains(a.HierarchyPath)
                    && codes.Contains(a.Code) && !visibleIds.Contains(a.Id))
                .Select(a => a.Code)
                .ToListAsync());
        }

        return (children, ancestors);
    }

    public async Task<bool> IsVisibleToPersonAsync(int assignmentId, Guid personGuid, CancellationToken ct = default)
    {
        var visibility = await LoadVisibilityContextAsync(new AssignmentViewer(personGuid, HasDepartmentScope: true), ct);
        return await IsVisibleAsync(assignmentId, visibility);
    }

    public async Task<Assignment> GetDetailByIdAsync(int id)
    {
        var query = context.Assignments
                .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
                .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department).ThenInclude(x => x.Admins)
                .Include(x => x.Category)
                .Include(x => x.Sections)
                .Include(x => x.Tags)
                .Include(x => x.Position)
                .AsQueryable();

        // KeyNotFoundException is what the API maps to 404; SingleAsync's InvalidOperationException was a 500.
        return await query.SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new KeyNotFoundException($"Assignment {id} was not found.");
    }

    public async Task<List<int>> GetAllDepartmentIdsAsync(int assignmentId)
    {
        var shared = await context.AssignmentDepartments.Where(x => x.AssignmentId == assignmentId).Select(x => x.DepartmentId).ToListAsync();
        var primary = await GetDepartmentIdAsync(assignmentId);
        return [.. shared.Concat(primary is int p ? [p] : []).Distinct()];
    }

    public async Task<int> CountSolversAsync(int id)
        => await context.AssignmentPeople.CountAsync(x => x.AssignmentId == id && x.Relationship == Relationship.Solver);

    // Same set as GetDirectChildPercentsAsync (deleted ones are filtered out globally).
    public async Task<bool> HasChildrenAsync(int id)
        => await context.Assignments.AnyAsync(x => x.ParentId == id);

    public async Task<bool> AnyOpenSubordinatesAsync(int id)
        => await context.Assignments.AnyAsync(x => x.ParentId == id && (x.State == State.Ongoing || x.State == State.InReview));

    public async Task<int?> GetPercentFinishedAsync(int id)
        => await context.Assignments.Where(x => x.Id == id).Select(x => (int?)x.PercentFinished).FirstOrDefaultAsync();

    public async Task<ReviewApprovers?> GetReviewApproversAsync(int id)
    {
        return await context.Assignments
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new ReviewApprovers(
                x.ResponsibleGuid,
                x.CreatedByGuid,
                x.ParentId == null,
                x.Position == null ? null : x.Position.ManagerGuid,
                x.Responsible == null ? null : x.Responsible.DeputyGuid,
                x.Position == null ? null : x.Position.Manager.DeputyGuid))
            .SingleOrDefaultAsync();
    }

    public async Task<AssignmentHierarchyNode?> GetAssignmentHierarchyById(
        int id, AssignmentVisibilityContext visibility)
    {
        var primary = await GetAssignmentsPrimaryAssignmentAsync(id);

        var node = await context.Assignments
            .Where(x => x.Id == id)
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(a => new AssignmentHierarchyNode
            {
                Id = a.Id,
                RootId = primary.Id,
                ResponsibleGuid = a.ResponsibleGuid,
                ParentId = a.ParentId,
                Level = a.Level,
                Code = a.Code,
                Name = a.Name,
                PercentFinished = a.PercentFinished,
                DateStarted = a.DateStarted,
                DateOfExpectedCompletion = a.DateOfExpectedCompletion,
                State = a.State,
                ParentState = a.Parent == null ? null : a.Parent.State,
                AssignmentPeople = a.AssignmentPeople.ToList()
            })
            .FirstOrDefaultAsync();

        if (node is null)
            return null;

        node.HasChildren = await HasVisibleChildrenAsync(node.Id, visibility);

        return node;
    }

    public async Task<List<AssignmentHierarchyNode>> GetHierarchyChildrenAsync(
        int id, AssignmentVisibilityContext visibility)
    {
        var nodes = await context.Assignments
            .Where(x => x.ParentId == id)
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            // A stable default (Number ↑); the page re-sorts each level on request.
            .OrderBy(x => x.Code)
            .Select(a => new AssignmentHierarchyNode
            {
                Id = a.Id,
                ResponsibleGuid = a.ResponsibleGuid,
                ParentId = a.ParentId,
                Level = a.Level,
                Code = a.Code,
                Name = a.Name,
                PercentFinished = a.PercentFinished,
                DateStarted = a.DateStarted,
                DateOfExpectedCompletion = a.DateOfExpectedCompletion,
                State = a.State,
                AssignmentPeople = a.AssignmentPeople.ToList()
            })
            .ToListAsync();

        if (nodes.Count == 0)
            return nodes;

        var nodeIds = nodes.Select(n => n.Id).ToList();

        // Second pass rather than a correlated subquery inside the projection: the visibility
        // predicate carries hierarchyid constants, and keeping it at the top level of its own query
        // keeps every term a plain index seek.
        var idsWithVisibleChildren = await context.Assignments
            .Where(x => x.ParentId != null && nodeIds.Contains(x.ParentId.Value))
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .Select(x => x.ParentId!.Value)
            .Distinct()
            .ToListAsync();

        foreach (var node in nodes)
            node.HasChildren = idsWithVisibleChildren.Contains(node.Id);

        return nodes;
    }

    /// <summary>
    /// Whether the viewer can see any child of this node. A locked child must not advertise itself
    /// through an expand arrow.
    /// </summary>
    private async Task<bool> HasVisibleChildrenAsync(int id, AssignmentVisibilityContext visibility)
        => await context.Assignments
            .Where(x => x.ParentId == id)
            .Where(AssignmentVisibility.VisibleTo(visibility, _ => true))
            .AnyAsync();

    public async Task<List<int>> GetDirectChildPercentsAsync(int id)
        => await context.Assignments
            .Where(x => x.ParentId == id)
            .Select(x => x.PercentFinished)
            .ToListAsync();

    public async Task<List<Assignment>> GetOpenDescendantsTrackedAsync(HierarchyId nodeId)
        => await context.Assignments
            .AsTracking()
            .Where(x => x.HierarchyPath.IsDescendantOf(nodeId) && x.HierarchyPath != nodeId
                && (x.State == State.Ongoing || x.State == State.InReview))
            .ToListAsync();

    public async Task<List<Assignment>> GetSubtreeTrackedAsync(HierarchyId rootPath)
        => await context.Assignments
            .AsTracking()
            .Where(x => x.HierarchyPath.IsDescendantOf(rootPath))
            .ToListAsync();

    public async Task<int> CountLiveDescendantsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var roots = await context.Assignments.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => x.HierarchyPath.ToString())
            .ToArrayAsync(ct); // strings parsed in SQL: one JSON parameter, not one per path (PERF-03)
        if (roots.Length == 0)
            return 0;

        return await context.Assignments.AsNoTracking()
            .Where(x => !ids.Contains(x.Id))
            .Where(x => roots.Any(r => x.HierarchyPath.IsDescendantOf(HierarchyId.Parse(r))))
            .CountAsync(ct);
    }

    public async Task<int> CountOpenDescendantsAsync(int id)
    {
        var path = await context.Assignments.Where(x => x.Id == id).Select(x => x.HierarchyPath).FirstOrDefaultAsync();
        if (path is null)
            return 0;

        return await context.Assignments.CountAsync(x => x.HierarchyPath.IsDescendantOf(path) && x.HierarchyPath != path
            && (x.State == State.Ongoing || x.State == State.InReview));
    }

    public async Task<List<Assignment>> GetCanceledByAncestorTrackedAsync(int ancestorId)
        => await context.Assignments
            .AsTracking()
            .Where(x => x.CanceledByAncestorId == ancestorId)
            .ToListAsync();

    public async Task<List<Assignment>> GetForNotificationAsync(IReadOnlyCollection<int> ids)
        => await context.Assignments
            .Include(x => x.AssignmentPeople)
            .Include(x => x.NotificationSettings)
            .Where(x => ids.Contains(x.Id))
            .OrderBy(x => x.HierarchyPath)
            .ToListAsync();

    public async Task<State?> GetStateAsync(int id)
        => await context.Assignments.Where(x => x.Id == id).Select(x => (State?)x.State).FirstOrDefaultAsync();

    /// <summary>
    /// The path and its ancestors, computed here so the query can seek on the unique HierarchyPath index
    /// (<c>constant.IsDescendantOf(column)</c> scans the table). The root "/" is included; no row has it.
    /// </summary>
    private static List<HierarchyId> PathAndAncestors(HierarchyId path, bool includeSelf = true)
    {
        var level = path.GetLevel();
        var result = new List<HierarchyId>(level + 1);
        for (var n = includeSelf ? 0 : 1; n <= level; n++)
            result.Add(path.GetAncestor(n)!);
        return result;
    }

    public async Task<List<Assignment>> FindAllAncestorsTrackedAsync(HierarchyId nodeId)
    {
        var ancestorPaths = PathAndAncestors(nodeId, includeSelf: false);
        return await context.Assignments
        .AsTracking()
        .Where(ancestor => ancestorPaths.Contains(ancestor.HierarchyPath))
       .OrderByDescending(ancestor => ancestor.HierarchyPath.GetLevel())
       .ToListAsync();
    }

    // Materialised, not streamed: the caller queries the same context per assignment, and an open
    // reader on the connection fails that without MARS ("already an open DataReader").
    // Deadlines are midnight of their date; the bounds are whole days, so a stray time of day
    // still lands on its date, and the column can use an index.
    public async Task<List<Assignment>> GetAssignmentsDueBetweenAsync(DateOnly fromExclusive, DateOnly toInclusive)
    {
        var from = fromExclusive.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var until = toInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return await context.Assignments.AsNoTracking()
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.CreatedBy)
            .Where(a => StateExtensions.DueDateNotifyable.Contains(a.State))
            .Where(a => a.DateOfExpectedCompletion >= from && a.DateOfExpectedCompletion < until)
            .ToListAsync();
    }

    public async Task<bool> IsRootSolverOrFunctionHolderAsync(Guid userId, int assId)
    {
        var currentAssignment = await context.Assignments.FirstOrDefaultAsync(a => a.Id == assId);
        if (currentAssignment == null)
        {
            return false;
        }
        var primaryAssignment = await context.Assignments
            .Include(o => o.AssignmentPeople)
            .ThenInclude(ap => ap.Person)
            .Include(o => o.Position).ThenInclude(f => f!.Manager)
            .SingleOrDefaultAsync(a => a.HierarchyPath == currentAssignment.HierarchyPath
            .GetAncestor(currentAssignment.HierarchyPath
            .GetLevel() - 1));
        if (primaryAssignment == null)
        {
            return false;
        }
        // The holder's deputy too, as for approval.
        if (primaryAssignment.Position is { } function
            && (function.ManagerGuid == userId || function.Manager?.DeputyGuid == userId))
        {
            return true;
        }
        var solvers = primaryAssignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Solver);

        return solvers.Any(s => s.PersonGuid == userId || s.Person.DeputyGuid == userId);
    }

    public async Task<bool> HasDirectParticipationInRootTreeAsync(int assId, Guid userGuid)
    {
        var currentAssignment = await context.Assignments
            .Where(a => a.Id == assId)
            .Select(a => new { a.HierarchyPath })
            .FirstOrDefaultAsync();

        if (currentAssignment == null)
            return false;

        var rootPath = await context.Assignments
            .Where(a => a.HierarchyPath.GetAncestor(1) == HierarchyId.GetRoot()
                        && currentAssignment.HierarchyPath.IsDescendantOf(a.HierarchyPath))
            .Select(a => a.HierarchyPath)
            .SingleOrDefaultAsync();

        if (rootPath == null)
            return false;

        return await context.Assignments
            .Where(a => a.HierarchyPath.IsDescendantOf(rootPath))
            .AnyAsync(a => a.CreatedByGuid == userGuid
                        || a.AssignmentPeople.Any(ap => ap.PersonGuid == userGuid));
    }

    public async Task<string?> GetAssignmentCodeById(int id)
    {
        var assignment = await context.Assignments.SingleAsync(x => x.Id == id);

        return assignment.Code;
    }

    public async Task<Guid> GetAssignmentStorageKeyAsync(int assignmentId, CancellationToken ct)
    {
        var publicId = await context.Assignments
            .Where(a => a.Id == assignmentId)
            .Select(a => a.PublicId)
            .FirstOrDefaultAsync(ct);

        if (publicId == Guid.Empty)
            throw new AssignmentStorageIntegrityException(assignmentId);

        return publicId;
    }

    public async Task<int?> GetDepartmentIdAsync(int assignmentId)
        => await context.Assignments
            .Where(a => a.Id == assignmentId)

            .Select(a => (int?)a.PrimaryDepartmentId)
            .FirstOrDefaultAsync();

    /// <summary>
    /// Everyone who is involved anywhere in the subtree rooted at <paramref name="rootPath"/>, or at
    /// or above its root, plus the deputies of all of them, plus the admins of the departments it is
    /// shared to, plus the position holder (and deputy) of the top-level task above it. These are precisely the people a lock does not hide the subtree from - super
    /// admins aside, which is a token role and has no database representation.
    /// </summary>
    public async Task<HashSet<Guid>> GetLockRetainedViewersAsync(
        HierarchyId rootPath, CancellationToken ct = default)
    {
        var scope = context.Assignments
            .AsNoTracking()
            .Where(a => a.HierarchyPath.IsDescendantOf(rootPath) || rootPath.IsDescendantOf(a.HierarchyPath));

        var participants = await scope
            .SelectMany(a => a.AssignmentPeople.Select(p => p.PersonGuid))
            .Distinct()
            .ToListAsync(ct);

        var owners = await scope
            .Select(a => new { a.CreatedByGuid, a.ResponsibleGuid })
            .ToListAsync(ct);

        var involved = participants
            .Concat(owners.Select(o => o.CreatedByGuid))
            .Concat(owners.Select(o => o.ResponsibleGuid))
            .Distinct()
            .ToList();

        var deputies = await context.People
            .AsNoTracking()
            .Where(p => involved.Contains(p.GUID) && p.DeputyGuid != null)
            .Select(p => p.DeputyGuid!.Value)
            .ToListAsync(ct);

        var departmentAdmins = await context.Assignments
            .AsNoTracking()
            .Where(a => a.HierarchyPath.IsDescendantOf(rootPath))
            .SelectMany(a => a.AssignmentDepartments.SelectMany(u => u.Department.Admins.Select(admin => admin.GUID)))
            .Distinct()
            .ToListAsync(ct);

        // The own position holder of the top-level task at or above the root, and their deputy (SEC-04).
        var functionHolders = await context.Assignments
            .AsNoTracking()
            .Where(a => a.ParentId == null && a.Position != null && rootPath.IsDescendantOf(a.HierarchyPath))
            .Select(a => new { a.Position!.ManagerGuid, a.Position.Manager.DeputyGuid })
            .ToListAsync(ct);
        var functionary = functionHolders.Select(f => f.ManagerGuid)
            .Concat(functionHolders.Where(f => f.DeputyGuid != null).Select(f => f.DeputyGuid!.Value));

        return [.. involved, .. deputies, .. departmentAdmins, .. functionary];
    }

    /// <summary>
    /// Drops the pins and notification subscriptions of everyone the lock now hides the subtree
    /// from, so no stale pin or due-date mail leaks the assignment after it is walled off.
    /// Returns how many people were affected.
    /// </summary>
    public async Task<int> PurgeLockedSubtreeSubscriptionsAsync(
        HierarchyId rootPath, IReadOnlySet<Guid> retained, CancellationToken ct = default)
    {
        var subtreeIds = await context.Assignments
            .AsNoTracking()
            .Where(a => a.HierarchyPath.IsDescendantOf(rootPath))
            .Select(a => a.Id)
            .ToListAsync(ct);

        var keep = retained.ToList();

        var pinners = await context.People
            .Include(p => p.PinnedAssignments)
            .Where(p => !keep.Contains(p.GUID) && p.PinnedAssignments.Any(a => subtreeIds.Contains(a.Id)))
            .ToListAsync(ct);

        foreach (var person in pinners)
            person.PinnedAssignments.RemoveAll(a => subtreeIds.Contains(a.Id));

        var subscriptions = await context.Set<TaskUserNotification>()
            .Where(n => subtreeIds.Contains(n.TaskId) && !keep.Contains(n.UserId))
            .ToListAsync(ct);

        context.Set<TaskUserNotification>().RemoveRange(subscriptions);

        return pinners.Select(p => p.GUID)
            .Concat(subscriptions.Select(n => n.UserId))
            .Distinct()
            .Count();
    }

    /// <summary>
    /// The pre-lock disclosure: how many people can see this subtree today and would not once it
    /// is locked. Members of the departments it is shared to, less everyone the lock retains.
    /// </summary>
    public async Task<int> CountViewersLosingVisibilityAsync(
        HierarchyId rootPath, CancellationToken ct = default)
    {
        var retained = await GetLockRetainedViewersAsync(rootPath, ct);
        var keep = retained.ToList();

        return await context.Assignments
            .AsNoTracking()
            .Where(a => a.HierarchyPath.IsDescendantOf(rootPath))
            .SelectMany(a => a.AssignmentDepartments.SelectMany(u => u.Department.Members.Select(m => m.GUID)))
            .Distinct()
            .Where(g => !keep.Contains(g))
            .CountAsync(ct);
    }

    public void SetOriginalRowVersion(Assignment assignment, byte[] rowVersion)
    {
        context.Entry(assignment).Property(x => x.RowVersion).OriginalValue = rowVersion;
    }
}
