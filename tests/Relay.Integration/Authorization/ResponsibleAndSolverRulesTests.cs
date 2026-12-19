using FluentValidation;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Validation;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// Task edit: people, against SQL Server:
/// <list type="bullet">
/// <item>The Responsible may be changed by the current Responsible, the creator, an admin of the
/// primary department or an app admin; sending the unchanged value is always fine.</item>
/// <item>One Solver: create takes one; edit replaces it, never adds a second; an older
/// multi-solver task can drop its extra ones but never the last.</item>
/// </list>
/// </summary>
public sealed class ResponsibleAndSolverRulesTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Guid _otherAdmin = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _solver2 = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly Guid _newOwner = Guid.NewGuid();

    private int _single, _legacy;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var admin = new Person { GUID = _admin };
        var otherAdmin = new Person { GUID = _otherAdmin };
        var solver = new Person { GUID = _solver };
        var solver2 = new Person { GUID = _solver2 };
        ctx.People.AddRange(new Person { GUID = _creator }, new Person { GUID = _owner }, admin, otherAdmin,
            solver, solver2, new Person { GUID = _stranger }, new Person { GUID = _newOwner });
        var department = new Department { Code = 1000, DepartmentName = "Department A", Abbreviation = "A", Admins = [admin] };
        ctx.Departments.AddRange(department, new Department { Code = 3266, DepartmentName = "Department B", Abbreviation = "B", Admins = [otherAdmin] });
        await ctx.SaveChangesAsync(ct);

        var single = Node(department.Id, "/1/", "1000 26 001");
        single.AddParticipant(_solver, Relationship.Solver, solver);
        // Saved with two solvers before the one-Solver rule.
        var legacy = Node(department.Id, "/2/", "1000 26 002");
        legacy.AddParticipant(_solver, Relationship.Solver, solver);
        legacy.AddParticipant(_solver2, Relationship.Solver, solver2);
        ctx.Assignments.AddRange(single, legacy);
        await ctx.SaveChangesAsync(ct);
        (_single, _legacy) = (single.Id, legacy.Id);
    }

    // ---- Who may change the Responsible ----

    [Theory]
    [InlineData("owner", true)]
    [InlineData("creator", true)]
    [InlineData("admin", true)]
    [InlineData("otherAdmin", false)]
    [InlineData("solver", false)]
    [InlineData("stranger", false)]
    public async Task Changing_the_Responsible(string who, bool allowed)
    {
        var caller = who switch
        {
            "owner" => _owner, "creator" => _creator, "admin" => _admin,
            "otherAdmin" => _otherAdmin, "solver" => _solver, _ => _stranger,
        };
        await using var ctx = CreateContext();
        (await Authz(ctx).CanChangeResponsibleAsync(_single, _newOwner, Caller(caller))).ShouldBe(allowed);
    }

    [Fact]
    public async Task Sending_the_same_Responsible_is_no_change()
    {
        await using var ctx = CreateContext();
        (await Authz(ctx).CanChangeResponsibleAsync(_single, _owner, Caller(_stranger))).ShouldBeTrue();
    }

    [Fact]
    public async Task App_admin_may_change_the_Responsible()
    {
        await using var ctx = CreateContext();
        var superAdmin = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, _stranger.ToString("D")), new Claim(ClaimTypes.Role, "SuperAdministrator")],
            authenticationType: "Test"));
        (await Authz(ctx).CanChangeResponsibleAsync(_single, _newOwner, superAdmin)).ShouldBeTrue();
    }

    // ---- One Solver ----

    [Fact]
    public async Task Create_takes_exactly_one_solver()
    {
        await using var ctx = CreateContext();
        var sut = new CreateAssignmentCommandValidator(Uow(ctx), AllVisible());

        (await sut.ValidateAsync(Create(_solver, _solver2))).Errors.Select(e => e.ErrorMessage)
            .ShouldContain(AssignmentRules.SolverOnlyOne);
        (await sut.ValidateAsync(Create(_solver))).Errors.Select(e => e.ErrorMessage)
            .ShouldNotContain(AssignmentRules.SolverOnlyOne);
    }

    [Fact]
    public async Task Edit_replaces_the_solver_and_never_adds_a_second()
    {
        await Inline(new SetAssignmentSolverCommand(_single, _solver2));
        (await Solvers(_single)).ShouldBe([_solver2]);

        (await Should.ThrowAsync<ValidationException>(() => Inline(new AddAssignmentPersonCommand(_single, _stranger, Relationship.Solver))))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.SolverIsSet);
    }

    [Fact]
    public async Task Edit_lets_an_older_task_drop_its_extra_solvers_but_not_the_last()
    {
        await Inline(new RemoveAssignmentPersonCommand(_legacy, _solver2, Relationship.Solver));
        (await Solvers(_legacy)).ShouldBe([_solver]);

        (await Should.ThrowAsync<ValidationException>(() => Inline(new RemoveAssignmentPersonCommand(_legacy, _solver, Relationship.Solver))))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.SolverRequired);
    }

    private Task<byte[]> Inline(object command) => InlineEdits.SendAsync(Fixture.ConnectionString, _creator, command);

    private async Task<List<Guid>> Solvers(int id)
    {
        await using var read = CreateContext();
        return await read.AssignmentPeople.Where(p => p.AssignmentId == id && p.Relationship == Relationship.Solver)
            .Select(p => p.PersonGuid).ToListAsync(TestContext.Current.CancellationToken);
    }

    private CreateAssignmentCommand Create(params Guid[] solvers) => new(
        new CreateAssignmentRequest
        {
            Name = "Task",
            Year = 2026,
            DateStarted = DateTime.Today,
            DateOfExpectedCompletion = DateTime.Today.AddDays(30),
            SectionIds = [1],
            SolverGuids = solvers.Select(g => g.ToString()).ToList(),
        },
        _creator.ToString(), IsAdmin: false, AllowBackdatedTaskDays: 0);

    private static IUnitOfWork Uow(RelayContext ctx)
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.PeopleRepository.Returns(new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance));
        return uow;
    }

    private static AssignmentAuthorizationService Authz(RelayContext ctx) => new(Uow(ctx));

    private static ClaimsPrincipal Caller(Guid guid) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, guid.ToString("D"))], authenticationType: "Test"));

    private Assignment Node(int departmentId, string path, string code)
    {
        var assignment = Assignment.Create(
            createdByGuid: _creator,
            name: "Task",
            description: string.Empty,
            year: 2026,
            level: 1,
            parentId: null,
            categoryId: null,
            dateStarted: new DateTime(2026, 1, 1),
            dateOfExpectedCompletion: new DateTime(2026, 12, 31),
            percentFinished: 0,
            dateCreated: new DateTime(2026, 1, 1),
            responsibleGuid: _owner);
        assignment.AssignHierarchyPath(HierarchyId.Parse(path));
        assignment.AssignCode(code);
        assignment.SetPrimaryDepartment(departmentId);
        return assignment;
    }

    // The validator also hides parents the caller cannot open (SEC-12); these tests are not about that.
    private static Relay.Core.Features.Assignments.Authorization.IAssignmentVisibilityResolver AllVisible()
    {
        var visibility = NSubstitute.Substitute.For<Relay.Core.Features.Assignments.Authorization.IAssignmentVisibilityResolver>();
        visibility.IsVisibleAsync(NSubstitute.Arg.Any<int>(), NSubstitute.Arg.Any<CancellationToken>()).Returns(true);
        return visibility;
    }
}
