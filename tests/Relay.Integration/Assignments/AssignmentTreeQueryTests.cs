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
/// The tree of matches: every match at any level comes under its
/// ancestors, which are context, not matches; paging counts trees; an ancestor the reader may not
/// open is a placeholder.
/// </summary>
public sealed class AssignmentTreeQueryTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _lockOwner = Guid.NewGuid();
    private int _department;
    private int _budget, _invoices, _invoiceAudit, _contractAudit, _store, _training, _plan, _secret, _secretAudit;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 10, DepartmentName = "Department A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _viewer }, new Person { GUID = _lockOwner });
        await ctx.SaveChangesAsync(ct);
        _department = department.Id;

        var budget = Node(_viewer, "26001", "Budget", "", "/1/", 1, null);
        var store = Node(_viewer, "26002", "Audit of stock", "", "/2/", 1, null);
        var training = Node(_viewer, "26003", "Courses", "", "/3/", 1, null);
        var nothing = Node(_viewer, "26004", "Nothing", "", "/4/", 1, null);
        var secret = Node(_lockOwner, "26005", "Secret", "", "/5/", 1, null);
        ctx.Assignments.AddRange(budget, store, training, nothing, secret);
        await ctx.SaveChangesAsync(ct);

        var invoices = Node(_viewer, "26001001", "Invoices", "", "/1/1/", 2, budget.Id);
        var contractAudit = Node(_viewer, "26001002", "Contract audit", "", "/1/2/", 2, budget.Id);
        var plan = Node(_viewer, "26003001", "Plan", "Training plan audit", "/3/1/", 2, training.Id);
        var secretAudit = Node(_lockOwner, "26005001", "Secret audit", "", "/5/1/", 2, secret.Id);
        secretAudit.AddParticipant(_viewer, Relationship.Solver);
        ctx.Assignments.AddRange(invoices, contractAudit, plan, secretAudit);
        await ctx.SaveChangesAsync(ct);

        var invoiceAudit = Node(_viewer, "26001001001", "Records audit", "", "/1/1/1/", 3, invoices.Id);
        ctx.Assignments.Add(invoiceAudit);
        plan.ChangeState(State.Completed, DateTime.Today);
        secret.Lock(_lockOwner, DateTime.UtcNow);
        await ctx.SaveChangesAsync(ct);

        (_budget, _invoices, _invoiceAudit, _contractAudit, _store, _training, _plan, _secret, _secretAudit) =
            (budget.Id, invoices.Id, invoiceAudit.Id, contractAudit.Id, store.Id, training.Id, plan.Id, secret.Id, secretAudit.Id);
    }

    private Assignment Node(Guid createdBy, string code, string name, string description, string path, int level, int? parentId)
    {
        var a = Assignment.Create(createdBy, name, description, 2026, level, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        return a;
    }

    private AssignmentGridFilters Filters(
        string? search = null, List<ListAssignmentsRequestState>? states = null,
        ListAssignmentsSortField sortBy = ListAssignmentsSortField.Code, int skip = 0, int take = 50)
        => new()
        {
            Year = 2026, DepartmentId = _department, Skip = skip, Take = take,
            Search = search, States = states, SortBy = sortBy,
        };

    private async Task<AssignmentTreePage> GridTree(AssignmentGridFilters filters)
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_viewer, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        return await repo.GetGridTreeAsync(filters, visibility, TestContext.Current.CancellationToken);
    }

    private static (int Id, int Depth, bool Matches, bool Hidden)[] Shape(AssignmentTreePage page)
        => page.Nodes.Select(n => (n.Id, n.Depth, n.Matches, n.Assignment is null)).ToArray();

    [Fact]
    public async Task A_search_brings_every_match_under_its_ancestors_depth_first()
    {
        var page = await GridTree(Filters("audit"));

        Shape(page).ShouldBe([
            (_budget, 0, false, false),
            (_invoices, 1, false, false),
            (_invoiceAudit, 2, true, false),
            (_contractAudit, 1, true, false),
            (_store, 0, true, false),
            (_training, 0, false, false),
            (_plan, 1, true, false),
            (_secret, 0, false, true),
            (_secretAudit, 1, true, false),
        ]);
        (page.RootCount, page.RootsTaken, page.MatchCount).ShouldBe((4, 4, 5));
        page.Nodes.Single(n => n.Id == _invoices).HasChildren.ShouldBeTrue();
        page.Nodes.Single(n => n.Id == _invoiceAudit).HasChildren.ShouldBeFalse();
        page.Nodes.Single(n => n.Id == _secretAudit).ParentId.ShouldBe(_secret);
    }

    [Fact]
    public async Task Paging_counts_whole_trees()
    {
        var first = await GridTree(Filters("audit", take: 2));
        first.Nodes.Where(n => n.Depth == 0).Select(n => n.Id).ShouldBe([_budget, _store]);
        first.Nodes.Count.ShouldBe(5);
        (first.RootCount, first.RootsTaken).ShouldBe((4, 2));

        var second = await GridTree(Filters("audit", skip: 2, take: 2));
        second.Nodes.Where(n => n.Depth == 0).Select(n => n.Id).ShouldBe([_training, _secret]);
    }

    [Fact]
    public async Task Siblings_follow_the_list_order()
    {
        var page = await GridTree(Filters("audit", sortBy: ListAssignmentsSortField.Name));

        // Audit of stock < Budget < Courses < Secret; under Budget, Contract audit < Invoices.
        page.Nodes.Where(n => n.Depth == 0).Select(n => n.Id).ShouldBe([_store, _budget, _training, _secret]);
        page.Nodes.Where(n => n.ParentId == _budget).Select(n => n.Id).ShouldBe([_contractAudit, _invoices]);
    }

    [Fact]
    public async Task A_state_filter_alone_finds_sub_tasks_too()
    {
        var page = await GridTree(Filters(states: [ListAssignmentsRequestState.Completed]));

        Shape(page).ShouldBe([(_training, 0, false, false), (_plan, 1, true, false)]);
    }

    [Fact]
    public async Task An_attachment_match_is_flagged()
    {
        await using (var ctx = CreateContext())
        {
            ctx.Attachments.Add(new Attachment
            {
                AssignmentId = _invoices, AuthorGuid = _viewer, Name = "Audit report.pdf", ContentType = "application/pdf",
                FilePath = "a.pdf", DateInserted = DateTime.UtcNow,
            });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var invoices = (await GridTree(Filters("audit"))).Nodes.Single(n => n.Id == _invoices);
        (invoices.Matches, invoices.MatchedInAttachment).ShouldBe((true, true));
    }

    [Fact]
    public async Task Nothing_matching_is_an_empty_page()
    {
        var page = await GridTree(Filters("nonexistent"));

        page.Nodes.ShouldBeEmpty();
        (page.RootCount, page.MatchCount).ShouldBe((0, 0));
    }

    [Fact]
    public async Task Personal_view_shows_the_person_s_matches_with_a_placeholder_for_a_locked_ancestor()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_viewer, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var page = await repo.GetPersonalTreeAsync(
            new PersonalAssignmentsFilter { PersonGuid = _viewer, YearFilter = 2026, Search = "secr", Take = 50 },
            visibility, TestContext.Current.CancellationToken);

        Shape(page).ShouldBe([(_secret, 0, false, true), (_secretAudit, 1, true, false)]);
    }

    [Fact]
    public async Task Children_of_several_parents_come_in_one_read_without_what_the_reader_may_not_see()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var stranger = Guid.NewGuid();
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(stranger, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var children = await repo.GetChildrenOfAsync([_budget, _invoices, _secret], null, visibility, TestContext.Current.CancellationToken);

        children.Select(c => (c.Assignment.Id, c.Assignment.ParentId, c.HasChildren)).ShouldBe([
            (_invoices, _budget, true),
            (_invoiceAudit, _invoices, false),
            (_contractAudit, _budget, false),
        ]);
    }
}
