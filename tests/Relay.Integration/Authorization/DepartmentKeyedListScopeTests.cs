using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// SEC-11: in a department-keyed list a plain member gets the department-wide register
/// only for their own department; admins of any department and super-admins keep it for every department. By-id reads
/// stay org-wide.
/// </summary>
public sealed class DepartmentKeyedListScopeTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private const int CodeA = 1000;
    private const int CodeB = 7935;

    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _memberOfA = Guid.NewGuid();
    private readonly Guid _adminOfA = Guid.NewGuid();
    private readonly Guid _superAdmin = Guid.NewGuid();
    private int _departmentA, _departmentB, _openInA, _openInB, _involvedInB;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var departmentA = new Department { Code = CodeA, DepartmentName = "A", Abbreviation = "A" };
        var departmentB = new Department { Code = CodeB, DepartmentName = "B", Abbreviation = "B" };
        ctx.Departments.AddRange(departmentA, departmentB);
        ctx.People.AddRange(new Person { GUID = _creator }, new Person { GUID = _memberOfA },
            new Person { GUID = _adminOfA }, new Person { GUID = _superAdmin });
        await ctx.SaveChangesAsync(ct);
        departmentA.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _adminOfA, ct));
        (_departmentA, _departmentB) = (departmentA.Id, departmentB.Id);

        var openInA = Node("1000 26 001", "/1/", _departmentA);
        var openInB = Node("7935 26 001", "/2/", _departmentB);
        var involvedInB = Node("7935 26 002", "/3/", _departmentB);
        involvedInB.AddParticipant(_memberOfA, Relationship.Solver);
        ctx.Assignments.AddRange(openInA, openInB, involvedInB);
        await ctx.SaveChangesAsync(ct);
        (_openInA, _openInB, _involvedInB) = (openInA.Id, openInB.Id, involvedInB.Id);
    }

    [Fact]
    public async Task A_plain_member_listing_another_department_gets_only_the_tasks_they_are_in()
        => (await ListAs(_memberOfA, CodeA, _departmentB)).ShouldBe([_involvedInB]);

    [Fact]
    public async Task A_plain_member_listing_their_own_department_gets_all_of_it()
    {
        // Own department: the whole department register, plus the task they are involved in elsewhere (involvement shows everywhere).
        var ids = await ListAs(_memberOfA, CodeA, _departmentA);
        ids.ShouldBe([_openInA, _involvedInB], ignoreOrder: true);
        ids.ShouldNotContain(_openInB);
    }

    [Fact]
    public async Task An_admin_of_another_department_lists_every_department()
        => (await ListAs(_adminOfA, CodeA, _departmentB)).ShouldBe([_openInB, _involvedInB], ignoreOrder: true);

    [Fact]
    public async Task A_super_admin_lists_every_department()
        => (await ListAs(_superAdmin, CodeA, _departmentB, superAdmin: true)).ShouldBe([_openInB, _involvedInB], ignoreOrder: true);

    [Fact]
    public async Task Reading_one_task_by_id_stays_org_wide()
    {
        var (resolver, _) = Resolver(_memberOfA, CodeA, superAdmin: false);
        (await resolver.IsVisibleAsync(_openInB, TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    private async Task<List<int>> ListAs(Guid user, int departmentCode, int departmentId, bool superAdmin = false)
    {
        var (resolver, ctx) = Resolver(user, departmentCode, superAdmin);
        var ct = TestContext.Current.CancellationToken;
        var visibility = await resolver.ForDepartmentAsync(departmentId, ct);
        var grid = new AssignmentGridFilters { Year = 2026, DepartmentId = departmentId, Skip = 0, Take = 100 };
        var result = await new AssignmentRepository(ctx).GetPrimaryByYearWithIncludesAsync(grid, visibility);
        return result.Items.Select(i => i.Assignment.Id).ToList();
    }

    private (AssignmentVisibilityResolver, Relay.Infra.Persistence.Context.RelayContext) Resolver(Guid user, int departmentCode, bool superAdmin)
    {
        var ctx = CreateContext();
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, user.ToString()), new(Relay.Core.Extensions.RelayClaimTypes.Department, departmentCode.ToString())];
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        return (new AssignmentVisibilityResolver(current, uow), ctx);
    }

    private Assignment Node(string code, string path, int departmentId)
    {
        var a = Assignment.Create(_creator, code, "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
