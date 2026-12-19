using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>Server side of "Personal view" and "Overdue tasks" after the list rework.</summary>
public sealed class PersonalAndLateQueryTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _me = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private int _department, _mineBudget, _mineAudit, _mineOld, _notMine, _mineCreated;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 10, DepartmentName = "Department A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _me }, new Person { GUID = _other });
        await ctx.SaveChangesAsync(ct);
        _department = department.Id;

        var past = DateTime.Today.AddDays(-10);
        var future = DateTime.Today.AddDays(10);

        var budget = Node("26002", "Café budget", 2026, "/1/", _other, future);
        budget.AddParticipant(_me, Relationship.Solver);
        var audit = Node("26001", "Stock audit", 2026, "/2/", _other, past);
        audit.AddParticipant(_me, Relationship.Coworker);
        var old = Node("25007", "Old audit", 2025, "/3/", _other, past);
        old.AddParticipant(_me, Relationship.Solver);
        // Moved on to 2026, so it stays in 2025: an open task that was not moved runs into 2026 too.
        old.MarkTransferred();
        var notMine = Node("26003", "Other task", 2026, "/4/", _other, past);
        // Created by me, with no relationship row: still mine under "all roles".
        var created = Node("26004", "My new task", 2026, "/5/", _me, future);

        ctx.Assignments.AddRange(budget, audit, old, notMine, created);
        await ctx.SaveChangesAsync(ct);
        (_mineBudget, _mineAudit, _mineOld, _notMine, _mineCreated) = (budget.Id, audit.Id, old.Id, notMine.Id, created.Id);
    }

    private Assignment Node(string code, string name, int year, string path, Guid createdBy, DateTime deadline)
    {
        var a = Assignment.Create(createdBy, name, "", year, 1, null, null, new DateTime(year, 1, 1), deadline, 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        return a;
    }

    private PersonalAssignmentsFilter Personal(string? search = null, ListAssignmentsSortField? sort = null)
        => new() { PersonGuid = _me, YearFilter = 2026, Search = search, SortBy = sort, Skip = 0, Take = 50 };

    [Fact]
    public async Task Personal_list_searches_and_sorts_like_the_main_list()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        (await repo.GetPersonalAssignments(Personal(sort: ListAssignmentsSortField.Code))).Items.Select(a => a.Id)
            .ShouldBe([_mineAudit, _mineBudget, _mineCreated]);
        (await repo.GetPersonalAssignments(Personal(search: "cafe"))).Items.Select(a => a.Id)
            .ShouldBe([_mineBudget]);
    }

    [Fact]
    public async Task Personal_tile_counts_follow_the_filters_and_search_but_not_the_state_or_role()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        // The state and the role are what the tiles themselves pick, so the counts ignore them.
        var searched = Personal(search: "audit");
        searched.SelectedStates = [ListAssignmentsRequestState.Completed];
        searched.AssignmentParticipation = AssignmentParticipation.Owner;
        var c = await repo.GetPersonalAssignmentsCountsAsync(searched);
        (c.TotalCount, c.TotalOverdue, c.CoworkingTotalCount, c.ResponsibleTotalCount).ShouldBe((1, 1, 1, 0));

        // A Deadline filter: the tile's total is the list's total for it.
        var dated = Personal();
        dated.DateCompletedTo = DateTime.Today;
        var listed = (await repo.GetPersonalAssignments(dated)).TotalCount;
        listed.ShouldBe(1);
        (await repo.GetPersonalAssignmentsCountsAsync(dated)).TotalCount.ShouldBe(listed);
    }

    [Fact]
    public async Task Personal_list_shows_every_row_any_tile_pick_matches()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        async Task<int[]> Listed(params PersonalPick[] picks)
        {
            var filter = Personal(sort: ListAssignmentsSortField.Code);
            filter.Picks = [.. picks];
            return (await repo.GetPersonalAssignments(filter)).Items.Select(a => a.Id).ToArray();
        }
        static PersonalPick Pick(AssignmentParticipation? role, ListAssignmentsRequestState? state) => new(role, state);

        // A whole tile OR a role in a state: the budget as Solver, the audit as a late Coworker.
        (await Listed(Pick(AssignmentParticipation.Responsible, null), Pick(AssignmentParticipation.Coworking, ListAssignmentsRequestState.Overdue)))
            .ShouldBe([_mineAudit, _mineBudget]);
        // The role and the state together: the audit is late, so not Ongoing.
        (await Listed(Pick(AssignmentParticipation.Coworking, ListAssignmentsRequestState.Ongoing))).ShouldBeEmpty();
        // "All"'s state row: the state in any role.
        (await Listed(Pick(null, ListAssignmentsRequestState.Overdue))).ShouldBe([_mineAudit]);
        (await Listed(Pick(AssignmentParticipation.Created, null))).ShouldBe([_mineCreated]);
        // No picks, or "All" itself among them: everything.
        (await Listed()).ShouldBe([_mineAudit, _mineBudget, _mineCreated]);
        (await Listed(Pick(null, null), Pick(AssignmentParticipation.Created, null))).ShouldBe([_mineAudit, _mineBudget, _mineCreated]);

        // The tiles' own counts ignore the picks.
        var picked = Personal();
        picked.Picks = [new(AssignmentParticipation.Created, null)];
        (await repo.GetPersonalAssignmentsCountsAsync(picked)).TotalCount.ShouldBe(3);
    }

    [Fact]
    public async Task Personal_counts_follow_the_year_and_an_empty_year_is_zeros()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var all = await repo.GetPersonalAssignmentsCountsAsync(_me);
        var thisYear = await repo.GetPersonalAssignmentsCountsAsync(_me, 2026);
        var empty = await repo.GetPersonalAssignmentsCountsAsync(_me, 1999);

        all.TotalCount.ShouldBe(4);
        thisYear.TotalCount.ShouldBe(3);
        thisYear.CreatedTotalCount.ShouldBe(1);
        thisYear.ResponsibleTotalCount.ShouldBe(1);
        thisYear.CoworkingTotalCount.ShouldBe(1);
        empty.TotalCount.ShouldBe(0);
    }

    /// <summary>Ongoing excludes Overdue in the personal counts and list too.</summary>
    [Fact]
    public async Task Personal_ongoing_excludes_overdue_in_counts_and_list()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var c = await repo.GetPersonalAssignmentsCountsAsync(_me, 2026);
        c.TotalOngoing.ShouldBe(2);          // budget, created — not the late audit
        c.TotalOverdue.ShouldBe(1);
        c.ResponsibleOngoingCount.ShouldBe(1);
        c.CoworkingOngoingCount.ShouldBe(0);
        c.CoworkingOverdueCount.ShouldBe(1);

        var filter = Personal();
        filter.SelectedStates = [ListAssignmentsRequestState.Ongoing];
        (await repo.GetPersonalAssignments(filter)).Items.Select(a => a.Id)
            .ShouldBe([_mineBudget, _mineCreated], ignoreOrder: true);
    }

    /// <summary>
    /// Responsible is its own role (ResponsibleGuid, not a relationship row), and every role counts
    /// In review apart from the rest, so a tile's sub-counts add up to its total.
    /// </summary>
    [Fact]
    public async Task Owner_role_and_in_review_counts()
    {
        int owned;
        await using (var ctx = CreateContext())
        {
            // Someone else created it and I am only its Responsible; it waits for approval.
            var a = Assignment.Create(_other, "Owned task", "", 2026, 1, null, null,
                new DateTime(2026, 1, 1), DateTime.Today.AddDays(5), 100, DateTime.UtcNow, responsibleGuid: _me);
            a.AssignHierarchyPath(HierarchyId.Parse("/6/"));
            a.AssignCode("26005");
            a.SetPrimaryDepartment(_department);
            a.AddParticipant(_me, Relationship.Coworker);
            a.ChangeState(State.InReview, null);
            ctx.Assignments.Add(a);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            owned = a.Id;
        }

        await using var repoCtx = CreateContext();
        var repo = new AssignmentRepository(repoCtx);

        var c = await repo.GetPersonalAssignmentsCountsAsync(_me, 2026);
        // Mine as Responsible: the one I created (Responsible defaults to the creator) and the owned one.
        c.OwnerTotalCount.ShouldBe(2);
        c.OwnerInReviewCount.ShouldBe(1);
        c.OwnerOngoingCount.ShouldBe(1);
        c.CoworkingInReviewCount.ShouldBe(1);
        c.TotalInReview.ShouldBe(1);
        (c.TotalOngoing + c.TotalInReview + c.TotalOverdue + c.TotalCompleted + c.TotalCanceled).ShouldBe(c.TotalCount);
        (c.CoworkingOngoingCount + c.CoworkingInReviewCount + c.CoworkingOverdueCount + c.CoworkingCompletedCount
            + c.CoworkingCanceledCount).ShouldBe(c.CoworkingTotalCount);

        var filter = Personal();
        filter.AssignmentParticipation = AssignmentParticipation.Owner;
        (await repo.GetPersonalAssignments(filter)).Items.Select(x => x.Id).ShouldBe([_mineCreated, owned], ignoreOrder: true);
    }

    /// <summary>Personal: the toggle starts on (every level, as before); off keeps level 1.</summary>
    [Fact]
    public async Task Personal_toggle_off_keeps_top_level_only()
    {
        int sub;
        await using (var ctx = CreateContext())
        {
            var child = Assignment.Create(_other, "Budget sub-task", "", 2026, 2, _mineBudget, null,
                new DateTime(2026, 1, 1), DateTime.Today.AddDays(5), 0, DateTime.UtcNow);
            child.AssignHierarchyPath(HierarchyId.Parse("/1/1/"));
            child.AssignCode("26002001");
            child.SetPrimaryDepartment(_department);
            child.AddParticipant(_me, Relationship.Solver);
            ctx.Assignments.Add(child);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            sub = child.Id;
        }

        await using var repoCtx = CreateContext();
        var repo = new AssignmentRepository(repoCtx);

        (await repo.GetPersonalAssignments(Personal())).Items.Select(a => a.Id).ShouldContain(sub);
        var off = Personal();
        off.IncludeSubAssignments = false;
        (await repo.GetPersonalAssignments(off)).Items.Select(a => a.Id).ShouldNotContain(sub);
    }

    [Fact]
    public async Task The_all_roles_count_is_exactly_what_the_all_roles_list_shows()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var counts = await repo.GetPersonalAssignmentsCountsAsync(_me, 2026);
        var list = await repo.GetPersonalAssignments(Personal());

        counts.TotalCount.ShouldBe(list.TotalCount);
    }

    [Fact]
    public async Task Without_a_year_the_main_list_spans_every_year()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_me, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var overdue = new AssignmentGridFilters
        {
            Year = null, DepartmentId = _department, Skip = 0, Take = 50, IsGlobalSearch = true,
            States = [ListAssignmentsRequestState.Overdue], SortBy = ListAssignmentsSortField.DateOfExpectedCompletion,
        };

        var result = await repo.GetPrimaryByYearWithIncludesAsync(overdue, visibility);
        result.Items.Select(i => i.Assignment.Id).ShouldBe([_mineOld, _mineAudit, _notMine], ignoreOrder: true);

        var counts = await repo.GetStateCountsAsync(overdue, visibility, TestContext.Current.CancellationToken);
        counts.Overdue.ShouldBe(3);
    }
}
