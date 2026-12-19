using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// Reads with no department key of their own (code search, pinned) through the real resolver
///: a department admin sees the locked tasks of the departments they
/// administer, and only those. The department claim carries a department code, which never equals the Id, so
/// it is set to the admin's own code here to show it plays no part.
/// </summary>
public sealed class DepartmentAdminLockBypassTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _lockOwner = Guid.NewGuid();
    private readonly Guid _adminOfA = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly Guid _adminOfB = Guid.NewGuid();
    private int _departmentA, _departmentB, _lockedInA, _lockedInB, _openInB, _childInB;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var departmentA = new Department { Code = 1000, DepartmentName = "A", Abbreviation = "A" };
        var departmentB = new Department { Code = 2000, DepartmentName = "B", Abbreviation = "B" };
        ctx.Departments.AddRange(departmentA, departmentB);
        ctx.People.AddRange(new Person { GUID = _lockOwner }, new Person { GUID = _adminOfA }, new Person { GUID = _stranger }, new Person { GUID = _adminOfB });
        await ctx.SaveChangesAsync(ct);
        departmentA.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _adminOfA, ct));
        departmentB.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _adminOfB, ct));
        (_departmentA, _departmentB) = (departmentA.Id, departmentB.Id);

        var lockedInA = Node("1000 26 001", "/1/", _departmentA);
        var lockedInB = Node("7935 26 001", "/2/", _departmentB);
        var openInB = Node("7935 26 002", "/3/", _departmentB);
        lockedInA.Lock(_lockOwner, DateTime.UtcNow);
        lockedInB.Lock(_lockOwner, DateTime.UtcNow);
        ctx.Assignments.AddRange(lockedInA, lockedInB, openInB);
        await ctx.SaveChangesAsync(ct);
        (_lockedInA, _lockedInB, _openInB) = (lockedInA.Id, lockedInB.Id, openInB.Id);

        var childInB = Node("7935 26 001 001", "/2/1/", _departmentB, parentId: _lockedInB);
        childInB.AddDepartment(_departmentB);
        ctx.Assignments.Add(childInB);
        await ctx.SaveChangesAsync(ct);
        _childInB = childInB.Id;
    }

    [Fact]
    public async Task A_department_admin_finds_the_locked_tasks_of_their_department_and_no_others()
    {
        (await SearchAs(_adminOfA, departmentCode: 1000)).ShouldBe([_lockedInA, _openInB], ignoreOrder: true);
    }

    [Fact]
    public async Task Anyone_else_finds_no_locked_task()
    {
        (await SearchAs(_stranger, departmentCode: 1000)).ShouldBe([_openInB]);
    }

    [Fact]
    public async Task A_department_admin_gets_no_locked_child_of_another_department()
    {
        (await ChildrenAs(_adminOfA, _departmentA, [_lockedInB])).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_department_admin_gets_the_locked_child_in_their_own_department()
    {
        (await ChildrenAs(_adminOfB, _departmentB, [_lockedInB])).ShouldBe([_childInB]);
    }

    private async Task<List<int>> ChildrenAs(Guid user, int departmentId, int[] parents)
    {
        await using var ctx = CreateContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, "0")], "test"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));

        var visibility = await new AssignmentVisibilityResolver(current, uow).ForDepartmentAsync(departmentId, TestContext.Current.CancellationToken);
        var children = await new AssignmentRepository(ctx).GetChildrenOfAsync(parents, departmentId, visibility, TestContext.Current.CancellationToken);
        return children.Select(c => c.Assignment.Id).ToList();
    }

    private async Task<List<int>> SearchAs(Guid user, int departmentCode)
    {
        await using var ctx = CreateContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, departmentCode.ToString())], "test"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));

        var visibility = await new AssignmentVisibilityResolver(current, uow).ForCallerAsync(TestContext.Current.CancellationToken);
        var found = await new AssignmentRepository(ctx).SearchPrimaryByCode("26", 50, visibility);
        return found.Select(a => a.Id).ToList();
    }

    private Assignment Node(string code, string path, int departmentId, int? parentId = null)
    {
        var a = Assignment.Create(_lockOwner, code, "", 2026, parentId is null ? 1 : 2, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
