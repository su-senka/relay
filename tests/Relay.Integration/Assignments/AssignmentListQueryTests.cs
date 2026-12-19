using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// The Assignments list's server side: one search across levels, the segment counts and the export
/// all read the same filtered query, so they must agree with each other and with the list.
/// </summary>
public sealed class AssignmentListQueryTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    // The seed lives in the current year and its "future" deadlines stay inside it: a deadline 30 days on
    // in December ran into the next year and put the seed in that year's list too.
    private static readonly int Year = DateTime.Today.Year;
    private static readonly DateTime EndOfYear = new(Year, 12, 31);

    private readonly Guid _viewer = Guid.NewGuid();
    private int _department;
    private int _budget, _audit, _training, _budgetChild, _budgetGrandchild;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 10, DepartmentName = "Department A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = _viewer });
        await ctx.SaveChangesAsync(ct);
        _department = department.Id;

        var future = DateTime.Today.AddDays(30) < EndOfYear ? DateTime.Today.AddDays(30) : EndOfYear;
        var past = DateTime.Today.AddDays(-5);

        var budget = Node("26001", "Café budget 2027", "", "/1/", 1, null, future);
        var audit = Node("26002", "Stock audit", "Warehouse stock check", "/2/", 1, null, past);
        var training = Node("26003", "Résumé training", "", "/3/", 1, null, future);
        training.ChangeState(State.Completed, DateTime.Today);
        ctx.Assignments.AddRange(budget, audit, training);
        await ctx.SaveChangesAsync(ct);

        var budgetChild = Node("26001001", "Audit faktur", "", "/1/1/", 2, budget.Id, future);
        ctx.Assignments.Add(budgetChild);
        await ctx.SaveChangesAsync(ct);

        var budgetGrandchild = Node("26001001001", "Inputs", "", "/1/1/1/", 3, budgetChild.Id, future);
        ctx.Assignments.Add(budgetGrandchild);
        await ctx.SaveChangesAsync(ct);

        (_budget, _audit, _training, _budgetChild, _budgetGrandchild) =
            (budget.Id, audit.Id, training.Id, budgetChild.Id, budgetGrandchild.Id);
    }

    private Assignment Node(string code, string name, string description, string path, int level, int? parentId, DateTime deadline)
    {
        var a = Assignment.Create(_viewer, name, description, Year, level, parentId, null,
            new DateTime(Year, 1, 1), deadline, 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        return a;
    }

    private AssignmentGridFilters Filters(
        string? search = null, List<ListAssignmentsRequestState>? states = null, bool subs = false, string? codePrefix = null)
        => new()
        {
            Year = Year, DepartmentId = _department, Skip = 0, Take = 100,
            Search = search, States = states, SortBy = ListAssignmentsSortField.Code,
            IncludeSubAssignments = subs, CodePrefix = codePrefix,
        };

    private async Task<(AssignmentRepository Repo, AssignmentVisibilityContext Visibility, Relay.Infra.Persistence.Context.RelayContext Ctx)> RepoAsync()
    {
        var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_viewer, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        return (repo, visibility, ctx);
    }

    private async Task<List<int>> ListIds(AssignmentGridFilters filters)
    {
        var (repo, visibility, ctx) = await RepoAsync();
        await using var _ = ctx;
        var result = await repo.GetPrimaryByYearWithIncludesAsync(filters, visibility);
        return result.Items.Select(i => i.Assignment.Id).ToList();
    }

    /// <summary>A task of this year due in March of the next shows under the next year too, in the list and in its counts.</summary>
    [Fact]
    public async Task A_task_shows_in_every_year_it_runs_in()
    {
        var ct = TestContext.Current.CancellationToken;
        int carried;
        await using (var ctx = CreateContext())
        {
            var a = Node("26004", "Runs into 2027", "", "/4/", 1, null, new DateTime(Year + 1, 3, 31));
            ctx.Assignments.Add(a);
            await ctx.SaveChangesAsync(ct);
            carried = a.Id;
        }

        var nextYear = Filters();
        nextYear.Year = Year + 1;
        (await ListIds(nextYear)).ShouldBe([carried]);

        var (repo, visibility, ctx2) = await RepoAsync();
        await using var _ = ctx2;
        var counts = await repo.GetStateCountsAsync(nextYear, visibility, ct);
        counts.Total.ShouldBe(1);
        counts.Ongoing.ShouldBe(1);

        // The year after is empty: the task ends in March of the next.
        nextYear.Year = Year + 2;
        (await ListIds(nextYear)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_missing_detail_is_not_found_not_a_server_error()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        (await repo.GetDetailByIdAsync(_budget)).Name.ShouldBe("Café budget 2027");
        await Should.ThrowAsync<KeyNotFoundException>(() => repo.GetDetailByIdAsync(int.MaxValue));
    }

    [Fact]
    public async Task Without_a_search_only_top_level_rows_are_listed()
        => (await ListIds(Filters())).ShouldBe([_budget, _audit, _training]);

    [Fact]
    public async Task With_the_toggle_a_search_reaches_every_level_and_brings_the_parent()
    {
        var (repo, visibility, ctx) = await RepoAsync();
        await using var _ = ctx;

        var result = await repo.GetPrimaryByYearWithIncludesAsync(Filters("audit", subs: true), visibility);

        result.Items.Select(i => i.Assignment.Id).ShouldBe([_budgetChild, _audit], ignoreOrder: true);
        result.Items.Single(i => i.Assignment.Id == _budgetChild).Assignment.Parent!.Code.ShouldBe("26001");
    }

    /// <summary>"Search sub-tasks" off: a search no longer widens the list.</summary>
    [Fact]
    public async Task Without_the_toggle_a_search_matches_top_level_only()
        => (await ListIds(Filters("audit"))).ShouldBe([_audit]);

    [Fact]
    public async Task Attachment_names_are_searched_but_not_deleted_or_hidden_ones()
    {
        await using (var ctx = CreateContext())
        {
            ctx.Attachments.AddRange(
                Attachment(_training, "Attendance sheet.pdf"),
                Attachment(_budget, "Deleted attendance.docx", deleted: true),
                Attachment(_audit, "Hidden attendance.docx", hidden: true));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await ListIds(Filters("attendance"))).ShouldBe([_training]);
    }

    private Attachment Attachment(int assignmentId, string name, bool deleted = false, bool hidden = false) => new()
    {
        AssignmentId = assignmentId, AuthorGuid = _viewer, Name = name, ContentType = "application/octet-stream",
        FilePath = name, DateInserted = DateTime.UtcNow, DateDeleted = deleted ? DateTime.UtcNow : null, IsHidden = hidden,
    };

    [Theory]
    [InlineData("26001", true)]       // the task and its subtree
    [InlineData("26 001 001", true)]
    [InlineData("26001*", true)]
    [InlineData("001", false)]        // never the middle of a number
    public async Task Code_prefix_matches_after_the_department_code(string prefix, bool budgetTree)
    {
        var ids = await ListIds(Filters(subs: true, codePrefix: prefix));
        if (budgetTree)
            ids.ShouldBe(prefix.StartsWith("26 001 001") ? [_budgetChild, _budgetGrandchild] : [_budget, _budgetChild, _budgetGrandchild], ignoreOrder: true);
        else
            ids.ShouldBeEmpty();
    }

    [Fact]
    public async Task Code_prefix_ignores_the_department_code_group()
    {
        await using (var ctx = CreateContext())
        {
            var other = await ctx.Assignments.SingleAsync(a => a.Id == _training, TestContext.Current.CancellationToken);
            other.AssignCode("1000 25 261 110");   // contains "26111", but does not start with it
            var mine = await ctx.Assignments.SingleAsync(a => a.Id == _audit, TestContext.Current.CancellationToken);
            mine.AssignCode("1000 26 111 001");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await ListIds(Filters(codePrefix: "26111"))).ShouldBe([_audit]);
    }

    [Theory]
    [InlineData("cafe")]       // no accent
    [InlineData("CAFÉ BUDGET")]   // other case
    [InlineData("resume")]     // é twice
    public async Task Name_search_ignores_case_and_diacritics(string term)
        => (await ListIds(Filters(term))).ShouldContain(term == "resume" ? _training : _budget);

    [Fact]
    public async Task A_number_matches_with_or_without_spaces()
    {
        (await ListIds(Filters("26 002"))).ShouldBe([_audit]);
        (await ListIds(Filters("26002"))).ShouldBe([_audit]);
    }

    [Fact]
    public async Task The_description_is_searched_too()
        => (await ListIds(Filters("warehouse"))).ShouldBe([_audit]);

    [Fact]
    public async Task Counts_ignore_the_state_filter_and_follow_the_levels_the_list_shows()
    {
        var (repo, visibility, ctx) = await RepoAsync();
        await using var _ = ctx;
        var ct = TestContext.Current.CancellationToken;

        // "Search sub-tasks" on: every level, the budget's child and grandchild too.
        var all = await repo.GetStateCountsAsync(Filters(states: [ListAssignmentsRequestState.Completed], subs: true), visibility, ct);
        all.ShouldBe(new AssignmentStateCounts(Total: 5, Ongoing: 3, InReview: 0, Overdue: 1, Completed: 1, Canceled: 0));
        (await ListIds(Filters(states: [ListAssignmentsRequestState.Ongoing], subs: true))).Count.ShouldBe(all.Ongoing);
        (await ListIds(Filters(states: [ListAssignmentsRequestState.Overdue], subs: true))).Count.ShouldBe(all.Overdue);
        (await ListIds(Filters(states: [ListAssignmentsRequestState.Completed], subs: true))).Count.ShouldBe(all.Completed);

        // Off: the top level only, like the rows, so "All" is the number of rows.
        var top = await repo.GetStateCountsAsync(Filters(states: [ListAssignmentsRequestState.Completed]), visibility, ct);
        top.ShouldBe(new AssignmentStateCounts(Total: 3, Ongoing: 1, InReview: 0, Overdue: 1, Completed: 1, Canceled: 0));
        (await ListIds(Filters())).Count.ShouldBe(top.Total);
    }

    /// <summary>
    /// Ongoing and Overdue are disjoint: an ongoing task past its deadline is only in Po
    /// deadline, so the segments add up to All.
    /// </summary>
    [Fact]
    public async Task Ongoing_and_overdue_are_disjoint_and_the_segments_add_up()
    {
        (await ListIds(Filters(states: [ListAssignmentsRequestState.Ongoing]))).ShouldBe([_budget]);   // top level
        (await ListIds(Filters(states: [ListAssignmentsRequestState.Overdue]))).ShouldBe([_audit]);
        (await ListIds(Filters(states: [ListAssignmentsRequestState.Ongoing, ListAssignmentsRequestState.Overdue])))
            .ShouldBe([_budget, _audit], ignoreOrder: true);

        var (repo, visibility, ctx) = await RepoAsync();
        await using var _ = ctx;
        var c = await repo.GetStateCountsAsync(Filters(), visibility, TestContext.Current.CancellationToken);
        (c.Ongoing + c.Overdue + c.InReview + c.Completed + c.Canceled).ShouldBe(c.Total);
    }

    [Fact]
    public async Task Export_follows_each_row_with_its_subtree_in_order()
    {
        var (repo, visibility, ctx) = await RepoAsync();
        await using var _ = ctx;
        var ct = TestContext.Current.CancellationToken;

        var flat = await repo.GetForExportAsync(Filters(), visibility, includeSubAssignments: false, ids: null, maxRows: 100, ct);
        flat.Select(a => a.Id).ShouldBe([_budget, _audit, _training]);

        var withSubs = await repo.GetForExportAsync(Filters(), visibility, includeSubAssignments: true, ids: null, maxRows: 100, ct);
        withSubs.Select(a => a.Id).ShouldBe([_budget, _budgetChild, _budgetGrandchild, _audit, _training]);

        var selection = await repo.GetForExportAsync(Filters(), visibility, includeSubAssignments: false, ids: [_audit], maxRows: 100, ct);
        selection.Select(a => a.Id).ShouldBe([_audit]);
    }

    /// <summary>
    /// "Overdue" means the task itself is ongoing and past its deadline — a parent is not late
    /// because one of its sub-assignments is.
    /// </summary>
    [Fact]
    public async Task A_task_is_not_overdue_because_of_a_late_sub_assignment()
    {
        int late;
        await using (var ctx = CreateContext())
        {
            var child = Node("26001002", "Late sub-task", "", "/1/2/", 2, _budget, DateTime.Today.AddDays(-3));
            ctx.Assignments.Add(child);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            late = child.Id;
        }

        (await ListIds(Filters(states: [ListAssignmentsRequestState.Overdue]))).ShouldBe([_audit]);
        (await ListIds(Filters(states: [ListAssignmentsRequestState.Overdue], subs: true))).ShouldBe([_audit, late], ignoreOrder: true);

        var (repo, visibility, repoCtx) = await RepoAsync();
        await using var _ = repoCtx;
        // With the sub-tasks: the audit and the late child itself — not its parent. Without: the audit only.
        (await repo.GetStateCountsAsync(Filters(subs: true), visibility, TestContext.Current.CancellationToken)).Overdue.ShouldBe(2);
        (await repo.GetStateCountsAsync(Filters(), visibility, TestContext.Current.CancellationToken)).Overdue.ShouldBe(1);
    }
}
