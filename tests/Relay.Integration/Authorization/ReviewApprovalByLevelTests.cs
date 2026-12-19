using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// Who may approve an assignment in review, against SQL
/// Server so the projection of the position holder's current holder is real:
/// <list type="bullet">
/// <item>Top level: the creator, whoever holds the position holder function now, an admin of the primary
/// department (and app admins). No Responsible.</item>
/// <item>Below: the Responsible (and the same admins), not the creator.</item>
/// <item>The function holder's and the Responsible's deputies too, not the creator's.</item>
/// </list>
/// </summary>
public sealed class ReviewApprovalByLevelTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _holder = Guid.NewGuid();
    private readonly Guid _nextHolder = Guid.NewGuid();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _departmentAdmin = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly Guid _holderDeputy = Guid.NewGuid();
    private readonly Guid _ownerDeputy = Guid.NewGuid();
    private readonly Guid _creatorDeputy = Guid.NewGuid();

    private int _departmentId, _functionId, _top, _sub;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var admin = new Person { GUID = _departmentAdmin };
        ctx.People.AddRange(
            new Person { GUID = _holderDeputy }, new Person { GUID = _ownerDeputy }, new Person { GUID = _creatorDeputy });
        await ctx.SaveChangesAsync(ct);
        ctx.People.AddRange(
            new Person { GUID = _creator, DeputyGuid = _creatorDeputy }, new Person { GUID = _holder, DeputyGuid = _holderDeputy },
            new Person { GUID = _nextHolder }, new Person { GUID = _owner, DeputyGuid = _ownerDeputy }, new Person { GUID = _stranger }, admin);
        var department = new Department { Code = 1000, DepartmentName = "Department", Abbreviation = "C", Admins = [admin] };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);
        _departmentId = department.Id;

        var function = new Position { DepartmentId = department.Id, ManagerGuid = _holder, Abbreviation = "CFO", PositionName = "Chief Financial Officer" };
        ctx.Positions.Add(function);
        await ctx.SaveChangesAsync(ct);
        _functionId = function.Id;

        // Responsible = _owner on both, so the test shows the top level ignores the Responsible.
        var top = Node("/1/", "1000 26 001", parentId: null);
        top.SetPosition(function.Id);
        ctx.Assignments.Add(top);
        await ctx.SaveChangesAsync(ct);
        _top = top.Id;

        var sub = Node("/1/1/", "1000 26 001 001", parentId: top.Id);
        ctx.Assignments.Add(sub);
        await ctx.SaveChangesAsync(ct);
        _sub = sub.Id;
    }

    [Fact]
    public async Task TopLevel_Creator_MayApprove() => (await Approve(_top, _creator)).ShouldBeTrue();

    [Fact]
    public async Task TopLevel_FunctionHolder_MayApprove() => (await Approve(_top, _holder)).ShouldBeTrue();

    [Fact]
    public async Task TopLevel_DepartmentAdminOfPrimaryDepartment_MayApprove() => (await Approve(_top, _departmentAdmin)).ShouldBeTrue();

    [Fact]
    public async Task TopLevel_Responsible_MayNotApprove() => (await Approve(_top, _owner)).ShouldBeFalse();

    [Fact]
    public async Task TopLevel_Stranger_MayNotApprove() => (await Approve(_top, _stranger)).ShouldBeFalse();

    [Fact]
    public async Task TopLevel_ApprovalFollowsTheFunction_WhenItsHolderChanges()
    {
        await using (var ctx = CreateContext())
        {
            var function = await ctx.Positions.SingleAsync(f => f.Id == _functionId, TestContext.Current.CancellationToken);
            function.ManagerGuid = _nextHolder;
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await Approve(_top, _nextHolder)).ShouldBeTrue();
        (await Approve(_top, _holder)).ShouldBeFalse();
    }

    [Fact]
    public async Task SubTask_Responsible_MayApprove() => (await Approve(_sub, _owner)).ShouldBeTrue();

    [Fact]
    public async Task SubTask_Creator_MayNotApprove() => (await Approve(_sub, _creator)).ShouldBeFalse();

    [Fact]
    public async Task TopLevel_FunctionHoldersDeputy_MayApprove() => (await Approve(_top, _holderDeputy)).ShouldBeTrue();

    [Fact]
    public async Task TopLevel_CreatorsDeputy_MayNotApprove() => (await Approve(_top, _creatorDeputy)).ShouldBeFalse();

    [Fact]
    public async Task TopLevel_ResponsiblesDeputy_MayNotApprove() => (await Approve(_top, _ownerDeputy)).ShouldBeFalse();

    [Fact]
    public async Task SubTask_ResponsiblesDeputy_MayApprove() => (await Approve(_sub, _ownerDeputy)).ShouldBeTrue();

    [Fact]
    public async Task SubTask_DepartmentAdminOfPrimaryDepartment_MayApprove() => (await Approve(_sub, _departmentAdmin)).ShouldBeTrue();

    private async Task<bool> Approve(int assignmentId, Guid caller)
    {
        await using var ctx = CreateContext();
        return await Sut(ctx).CanApproveReviewAsync(assignmentId, Caller(caller));
    }

    private static AssignmentAuthorizationService Sut(RelayContext ctx)
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.PeopleRepository.Returns(new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance));
        return new AssignmentAuthorizationService(uow);
    }

    private static ClaimsPrincipal Caller(Guid guid) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, guid.ToString("D"))], authenticationType: "Test"));

    private Assignment Node(string path, string code, int? parentId)
    {
        var assignment = Assignment.Create(
            createdByGuid: _creator,
            name: "Task",
            description: string.Empty,
            year: 2026,
            level: 1,
            parentId: parentId,
            categoryId: null,
            dateStarted: new DateTime(2026, 1, 1),
            dateOfExpectedCompletion: new DateTime(2026, 12, 31),
            percentFinished: 100,
            dateCreated: new DateTime(2026, 1, 1),
            responsibleGuid: _owner);
        assignment.AssignHierarchyPath(HierarchyId.Parse(path));
        assignment.AssignCode(code);
        assignment.SetPrimaryDepartment(_departmentId);
        return assignment;
    }
}
