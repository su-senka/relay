using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// Locking is not enough on its own: a pin or a due-date subscription taken before the lock would
/// keep surfacing the subtree to someone it now hides it from.
/// </summary>
public sealed class LockedAssignmentPurgeTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private int _departmentA;
    private int _lockRoot, _underLock;

    private readonly Guid _lockOwner = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _solverDeputy = Guid.NewGuid();
    private readonly Guid _bystander = Guid.NewGuid();
    private readonly Guid _departmentAdmin = Guid.NewGuid();

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var departmentA = new Department { Code = 10, DepartmentName = "Department A", Abbreviation = "A" };
        ctx.Departments.Add(departmentA);
        ctx.People.AddRange(
            new Person { GUID = _lockOwner },
            new Person { GUID = _solverDeputy },
            new Person { GUID = _solver, DeputyGuid = _solverDeputy },
            new Person { GUID = _bystander },
            new Person { GUID = _departmentAdmin });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _departmentA = departmentA.Id;

        departmentA.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _departmentAdmin, TestContext.Current.CancellationToken));
        departmentA.Members.AddRange(await ctx.People.ToListAsync(TestContext.Current.CancellationToken));

        var root = Node(_lockOwner, "10 26 002", "/2/", 1, null);
        root.AddParticipant(_solver, Relationship.Solver);
        ctx.Assignments.Add(root);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _lockRoot = root.Id;

        var child = Node(_lockOwner, "10 26 002 001", "/2/1/", 2, root.Id);
        ctx.Assignments.Add(child);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _underLock = child.Id;

        // Everyone pins and subscribes to the child before the lock lands.
        foreach (var guid in new[] { _lockOwner, _solver, _solverDeputy, _bystander, _departmentAdmin })
        {
            var person = await ctx.People.Include(p => p.PinnedAssignments)
                .SingleAsync(p => p.GUID == guid, TestContext.Current.CancellationToken);
            person.PinnedAssignments.Add(child);
            ctx.Set<TaskUserNotification>().Add(new TaskUserNotification
            {
                UserId = guid,
                TaskId = child.Id,
                Settings = NotificationSettingFlags.None,
            });
        }

        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Assignment Node(Guid createdBy, string code, string path, int level, int? parentId)
    {
        var a = Assignment.Create(createdBy, code, "", 2026, level, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_departmentA);
        return a;
    }

    [Fact]
    public async Task RetainedViewers_AreTheInvolved_TheirDeputies_AndTheDepartmentAdmins()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var rootPath = HierarchyId.Parse("/2/");

        var retained = await repo.GetLockRetainedViewersAsync(rootPath, TestContext.Current.CancellationToken);

        retained.ShouldContain(_lockOwner);
        retained.ShouldContain(_solver);
        retained.ShouldContain(_solverDeputy);
        retained.ShouldContain(_departmentAdmin);
        retained.ShouldNotContain(_bystander);
    }

    [Fact]
    public async Task Purge_DropsPinsAndSubscriptionsOfEveryoneTheLockNowHidesItFrom()
    {
        var rootPath = HierarchyId.Parse("/2/");

        await using (var ctx = CreateContext())
        {
            var repo = new AssignmentRepository(ctx);
            var retained = await repo.GetLockRetainedViewersAsync(rootPath, TestContext.Current.CancellationToken);

            var affected = await repo.PurgeLockedSubtreeSubscriptionsAsync(rootPath, retained, TestContext.Current.CancellationToken);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            affected.ShouldBe(1);
        }

        await using var read = CreateContext();

        var pinners = await read.People
            .Include(p => p.PinnedAssignments)
            .Where(p => p.PinnedAssignments.Any(a => a.Id == _underLock))
            .Select(p => p.GUID)
            .ToListAsync(TestContext.Current.CancellationToken);

        pinners.ShouldNotContain(_bystander);
        pinners.ShouldContain(_lockOwner);
        pinners.ShouldContain(_solver);
        pinners.ShouldContain(_solverDeputy);
        pinners.ShouldContain(_departmentAdmin);

        var subscribers = await read.Set<TaskUserNotification>()
            .Where(n => n.TaskId == _underLock)
            .Select(n => n.UserId)
            .ToListAsync(TestContext.Current.CancellationToken);

        subscribers.ShouldNotContain(_bystander);
        subscribers.Count.ShouldBe(4);
    }

    [Fact]
    public async Task Disclosure_CountsTheDepartmentMembersWhoWouldLoseSight()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        // Five members; four are retained, so only the bystander loses visibility.
        (await repo.CountViewersLosingVisibilityAsync(HierarchyId.Parse("/2/"), TestContext.Current.CancellationToken)).ShouldBe(1);
    }
}
