using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// What one task's history and notices may name of another,
/// against SQL Server since the lock rule rests on hierarchyid:
/// <code>
/// /1/        root (open)            the viewer sees it through the department
/// /1/1/      secret (LOCKED)        the viewer is not on it
/// /1/2/      open sub-task
/// /1/3/      deleted, was LOCKED
/// /2/        top (LOCKED)
/// /2/1/      mine                   the viewer is the Solver here, so sees it, not its parent
/// </code>
/// </summary>
public sealed class RelatedTaskRedactionTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _viewer = Guid.NewGuid();
    private int _root, _top, _mine;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 13, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _owner }, new Person { GUID = _viewer });
        await ctx.SaveChangesAsync(ct);

        var root = Node("/1/", "13 26 001", null, department.Id);
        var top = Node("/2/", "13 26 002", null, department.Id);
        top.Lock(_owner, DateTime.UtcNow);
        ctx.Assignments.AddRange(root, top);
        await ctx.SaveChangesAsync(ct);

        var secret = Node("/1/1/", "13 26 001 01", root.Id, department.Id);
        secret.Lock(_owner, DateTime.UtcNow);
        var open = Node("/1/2/", "13 26 001 02", root.Id, department.Id);
        var gone = Node("/1/3/", "13 26 001 03", root.Id, department.Id);
        gone.Lock(_owner, DateTime.UtcNow);
        var mine = Node("/2/1/", "13 26 002 01", top.Id, department.Id);
        mine.AddParticipant(_viewer, Relationship.Solver);
        ctx.Assignments.AddRange(secret, open, gone, mine);
        await ctx.SaveChangesAsync(ct);

        await ctx.Assignments.IgnoreQueryFilters().Where(a => a.Id == gone.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.DeletedAtUtc, DateTime.UtcNow), ct);

        (_root, _top, _mine) = (root.Id, top.Id, mine.Id);
    }

    [Fact]
    public async Task A_parents_history_hides_locked_sub_tasks_deleted_ones_included()
    {
        var (children, _) = await Hidden(_viewer, _root, ["13 26 001 01", "13 26 001 02", "13 26 001 03", "13 26 001 99"], []);

        // "99" never existed here, so it was never locked and stays named.
        children.ShouldBe(["13 26 001 01", "13 26 001 03"], ignoreOrder: true);
    }

    [Fact]
    public async Task A_sub_tasks_history_hides_a_locked_ancestor()
    {
        var (_, ancestors) = await Hidden(_viewer, _mine, [], ["13 26 002"]);

        ancestors.ShouldBe(["13 26 002"]);
    }

    [Fact]
    public async Task The_lock_owner_sees_every_name()
    {
        (await Hidden(_owner, _root, ["13 26 001 01", "13 26 001 03"], [])).Children.ShouldBeEmpty();
        (await Hidden(_owner, _mine, [], ["13 26 002"])).Ancestors.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_notice_names_the_ancestor_only_to_whoever_may_open_it()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        (await repo.IsVisibleToPersonAsync(_top, _viewer, TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await repo.IsVisibleToPersonAsync(_top, _owner, TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    private async Task<(IReadOnlySet<string> Children, IReadOnlySet<string> Ancestors)> Hidden(
        Guid viewer, int id, string[] children, string[] ancestors)
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(new AssignmentViewer(viewer, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        return await repo.HiddenRelatedCodesAsync(id, children, ancestors, visibility);
    }

    private Assignment Node(string path, string code, int? parentId, int departmentId)
    {
        var a = Assignment.Create(_owner, "Task " + code, "", 2026, 0, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
