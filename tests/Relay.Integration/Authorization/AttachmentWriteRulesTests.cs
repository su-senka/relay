using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// Write on a task and its attachments, against SQL Server
/// so the includes and the root lookup are real. All checks run on a sub-task, so the level-1
/// manager rule cannot grant anything.
/// <list type="bullet">
/// <item>"Informed" reads, never writes.</item>
/// <item>The Responsible's deputy writes.</item>
/// <item>From the root: its Solver (and deputy) and the current holder of its position holder function
///.</item>
/// </list>
/// </summary>
public sealed class AttachmentWriteRulesTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _ownerDeputy = Guid.NewGuid();
    private readonly Guid _informed = Guid.NewGuid();
    private readonly Guid _coworker = Guid.NewGuid();
    private readonly Guid _rootSolver = Guid.NewGuid();
    private readonly Guid _rootSolverDeputy = Guid.NewGuid();
    private readonly Guid _holder = Guid.NewGuid();
    private readonly Guid _holderDeputy = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();

    private int _departmentId, _sub;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var informed = new Person { GUID = _informed };
        var coworker = new Person { GUID = _coworker };
        var rootSolver = new Person { GUID = _rootSolver, DeputyGuid = _rootSolverDeputy };
        ctx.People.AddRange(
            new Person { GUID = _creator }, new Person { GUID = _owner, DeputyGuid = _ownerDeputy },
            new Person { GUID = _ownerDeputy }, informed, coworker, rootSolver,
            new Person { GUID = _rootSolverDeputy }, new Person { GUID = _holder, DeputyGuid = _holderDeputy },
            new Person { GUID = _holderDeputy }, new Person { GUID = _stranger });
        var department = new Department { Code = 1000, DepartmentName = "Department", Abbreviation = "C" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);
        _departmentId = department.Id;

        var function = new Position { DepartmentId = department.Id, ManagerGuid = _holder, Abbreviation = "CFO", PositionName = "Chief Financial Officer" };
        ctx.Positions.Add(function);
        await ctx.SaveChangesAsync(ct);

        var top = Node("/1/", "1000 26 001", parentId: null);
        top.SetPosition(function.Id);
        top.AddParticipant(_rootSolver, Relationship.Solver, rootSolver);
        ctx.Assignments.Add(top);
        await ctx.SaveChangesAsync(ct);

        var sub = Node("/1/1/", "1000 26 001 001", parentId: top.Id);
        sub.AddParticipant(_informed, Relationship.Informed, informed);
        sub.AddParticipant(_coworker, Relationship.Coworker, coworker);
        ctx.Assignments.Add(sub);
        await ctx.SaveChangesAsync(ct);
        _sub = sub.Id;
    }

    [Fact]
    public async Task Informed_CannotWrite_ButCanRead()
    {
        (await Write(_informed)).ShouldBeFalse();
        await using var ctx = CreateContext();
        (await Sut(ctx).CanReadAttachmentsAsync(_sub, Caller(_informed))).ShouldBeTrue();
    }

    [Fact]
    public async Task Coworker_CanWrite() => (await Write(_coworker)).ShouldBeTrue();

    [Fact]
    public async Task Responsible_CanWrite() => (await Write(_owner)).ShouldBeTrue();

    [Fact]
    public async Task DeputyOfResponsible_CanWrite() => (await Write(_ownerDeputy)).ShouldBeTrue();

    [Fact]
    public async Task RootSolver_AndDeputy_CanWrite()
    {
        (await Write(_rootSolver)).ShouldBeTrue();
        (await Write(_rootSolverDeputy)).ShouldBeTrue();
    }

    [Fact]
    public async Task RootFunctionHolder_CanWrite() => (await Write(_holder)).ShouldBeTrue();

    [Fact]
    public async Task DeputyOfRootFunctionHolder_CanWrite() => (await Write(_holderDeputy)).ShouldBeTrue();

    [Fact]
    public async Task Stranger_CannotWrite() => (await Write(_stranger)).ShouldBeFalse();

    private async Task<bool> Write(Guid caller)
    {
        await using var ctx = CreateContext();
        return await Sut(ctx).CanWriteAttachmentsAsync(_sub, Caller(caller));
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
            percentFinished: 0,
            dateCreated: new DateTime(2026, 1, 1),
            responsibleGuid: _owner);
        assignment.AssignHierarchyPath(HierarchyId.Parse(path));
        assignment.AssignCode(code);
        assignment.SetPrimaryDepartment(_departmentId);
        return assignment;
    }
}
