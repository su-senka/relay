using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// PERF-03: with a lock anywhere, a heavy creator's involvement paths went into the predicate one SQL
/// parameter each, and SQL Server refuses more than 2,100 parameters per statement.
/// </summary>
public sealed class ManyInvolvementPathsTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private const int Roots = 2_200;

    private readonly Guid _heavy = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private int _department, _firstRoot, _lockedByOther, _child;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        ctx.ChangeTracker.AutoDetectChangesEnabled = false;

        var department = new Department { Code = 10, DepartmentName = "Department", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _heavy }, new Person { GUID = _other });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _department = department.Id;
        department.Members.AddRange(await ctx.People.ToListAsync(TestContext.Current.CancellationToken));

        var rows = new List<Assignment>();
        for (var i = 1; i <= Roots; i++)
            rows.Add(Node(_heavy, $"10 26 {i:0000}", $"/{i}/"));
        var locked = Node(_other, "10 26 9999", $"/{Roots + 1}/");
        locked.Lock(_other, DateTime.UtcNow);
        rows.Add(locked);

        ctx.Assignments.AddRange(rows);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _firstRoot = rows[0].Id;

        // A sub-task of the first root, made by someone else, and a file on the first root.
        var child = Node(_other, "10 26 0001 01", "/1/1/");
        ctx.Assignments.Add(child);
        ctx.Attachments.Add(new Attachment
        {
            AssignmentId = _firstRoot, AuthorGuid = _heavy, Name = "secret-plan.docx", ContentType = "application/octet-stream",
            FilePath = "a.docx", DateInserted = DateTime.UtcNow,
        });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _child = child.Id;
        _lockedByOther = locked.Id;
    }

    private Assignment Node(Guid createdBy, string code, string path)
    {
        var a = Assignment.Create(createdBy, code, "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        return a;
    }

    [Fact]
    public async Task ACreatorOfThousandsOfRootTasks_StillGetsTheirLists_WithALockSomewhere()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_heavy, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        visibility.InvolvedPaths.Count.ShouldBe(Roots);

        // The query text must not carry one parameter per path.
        var sql = ctx.Assignments.Where(AssignmentVisibility.VisibleTo(visibility, _ => true)).ToQueryString();
        sql.ShouldContain("OPENJSON");
        sql.ShouldNotContain("@involvedPaths1");
        sql.ShouldNotContain("hierarchyid '$'");

        (await repo.IsVisibleAsync(_firstRoot, visibility)).ShouldBeTrue();
        (await repo.IsVisibleAsync(_lockedByOther, visibility)).ShouldBeFalse();

        var grid = await repo.GetPrimaryByYearWithIncludesAsync(
            new AssignmentGridFilters { Year = 2026, DepartmentId = _department, Skip = 0, Take = 50, IsGlobalSearch = true }, visibility);
        grid.Items.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task ExportWithSubTasks_ForThousandsOfMatchedRows_ExpandsTheSubtrees()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_heavy, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var rows = await repo.GetForExportAsync(
            new AssignmentGridFilters { Year = 2026, DepartmentId = _department, Take = 10_000 }, visibility,
            includeSubAssignments: true, ids: null, maxRows: 5_000, TestContext.Current.CancellationToken);

        rows.Count.ShouldBe(Roots + 1);
        rows.ShouldContain(r => r.Id == _child);
    }

    [Fact]
    public async Task TheFileNameSearch_ForACreatorOfThousandsOfRootTasks_Works()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_heavy, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var page = await repo.GetPrimaryByYearWithIncludesAsync(
            new AssignmentGridFilters { Year = 2026, DepartmentId = _department, Skip = 0, Take = 50, IsGlobalSearch = true, Search = "secret" }, visibility);

        page.Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task CountLiveDescendants_WithThousandsOfIds_Works()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var ids = await ctx.Assignments.Where(a => a.CreatedByGuid == _heavy).Select(a => a.Id).ToListAsync(TestContext.Current.CancellationToken);
        ids.Count.ShouldBe(Roots);

        (await repo.CountLiveDescendantsAsync(ids, TestContext.Current.CancellationToken)).ShouldBe(1);
    }
}
