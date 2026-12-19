using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Unit.Authorization;

public sealed class AuthorizeAssignmentEditTests
{
    private const int Department = 7;
    private const int AssignmentId = 5;

    private static (AssignmentAuthorizationService Sut, IDepartmentsRepository Departments, IAssignmentRepository Assignments, IPeopleRepository People) Build()
    {
        var departments = Substitute.For<IDepartmentsRepository>();
        var assignments = Substitute.For<IAssignmentRepository>();
        var people = Substitute.For<IPeopleRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(departments);
        uow.AssignmentRepository.Returns(assignments);
        uow.PeopleRepository.Returns(people);
        return (new AssignmentAuthorizationService(uow), departments, assignments, people);
    }

    private static Person P(Guid guid, Guid? deputy = null) => new() { GUID = guid, DeputyGuid = deputy };

    private static Assignment Assignment(Person creator, int? parentId, params Person[] participants)
        => Assignment(creator, parentId, Relationship.Coworker, participants);

    private static Assignment Assignment(Person creator, int? parentId, Relationship relationship, params Person[] participants)
    {
        var assignment = Relay.Core.Domain.Entities.Assignment.Create(
            createdByGuid: creator.GUID, name: "n", description: "", year: 2025, level: 1,
            parentId: parentId, categoryId: null, dateStarted: default, dateOfExpectedCompletion: default,
            percentFinished: 0, dateCreated: default);
        assignment.Id = AssignmentId;
        assignment.CreatedBy = creator;
        assignment.Responsible = creator;
        foreach (var p in participants)
            assignment.AddParticipant(p.GUID, relationship, p);
        return assignment;
    }

    [Fact]
    public async Task DepartmentAdmin_IsAllowed_WithoutLoadingAssignment()
    {
        var caller = Guid.NewGuid();
        var (sut, departments, assignments, _) = Build();
        departments.IsDepartmentAdminAsync(Department, caller).Returns(true);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
        await assignments.DidNotReceive().GetByIdAsync(Arg.Any<int>());
    }

    [Fact]
    public async Task CallerWithNoPeopleRow_WhoIsNotInvolved_IsRefused_NotAnException()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, people) = Build();
        people.GetByGuidAsync(caller).Returns<Person>(_ => throw new KeyNotFoundException());
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeFalse();
        await people.DidNotReceive().GetByGuidAsync(Arg.Any<Guid>());
    }

    [Fact]
    public async Task TwoChecksOnOneAssignmentInOneInstance_LookUpTheDepartmentAndItsAdminsOnce()
    {
        var caller = Guid.NewGuid();
        var (sut, departments, assignments, _) = Build();
        assignments.GetDepartmentIdAsync(AssignmentId).Returns(Department);
        departments.IsDepartmentAdminAsync(Department, caller).Returns(false);
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(caller), parentId: 1));
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, caller.ToString())], "test"));

        (await sut.CanEditAssignmentAsync(AssignmentId, user)).ShouldBeTrue();
        (await sut.CanReadAttachmentsAsync(AssignmentId, user)).ShouldBeTrue();

        await assignments.Received(1).GetDepartmentIdAsync(AssignmentId);
        await departments.Received(1).IsDepartmentAdminAsync(Department, caller);
    }

    [Fact]
    public async Task Creator_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(caller), parentId: 1));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task InvolvedPerson_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId)
            .Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1, participants: P(caller)));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeputyOfInvolvedPerson_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var participant = P(Guid.NewGuid(), deputy: caller);
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId)
            .Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1, participants: participant));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeputyOfCreator_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId)
            .Returns(Assignment(creator: P(Guid.NewGuid(), deputy: caller), parentId: 1));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Informed_IsDenied()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId)
            .Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1, Relationship.Informed, P(caller)));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeputyOfInformed_IsDenied()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId)
            .Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1, Relationship.Informed, P(Guid.NewGuid(), deputy: caller)));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeFalse();
    }

    [Fact]
    public async Task Solver_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId)
            .Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1, Relationship.Solver, P(caller)));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task DeputyOfResponsible_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        var assignment = Assignment(creator: P(Guid.NewGuid()), parentId: 1);
        var responsible = P(Guid.NewGuid(), deputy: caller);
        assignment.AssignResponsible(responsible.GUID);
        assignment.Responsible = responsible;
        assignments.GetByIdAsync(AssignmentId).Returns(assignment);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Root_DepartmentManagerOrDeputy_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, people) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(Guid.NewGuid()), parentId: null));
        people.IsPersonManagerOrDeputyAsync(caller, Department).Returns(true);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Child_DepartmentManagerGrant_IsNotConsulted()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, people) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 99));
        people.IsPersonManagerOrDeputyAsync(caller, Department).Returns(true);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeFalse();
        await people.DidNotReceive().IsPersonManagerOrDeputyAsync(Arg.Any<Guid>(), Arg.Any<int>());
    }

    [Fact]
    public async Task AncestorResponsible_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1));
        assignments.IsRootSolverOrFunctionHolderAsync(caller, AssignmentId).Returns(true);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Unrelated_IsDenied()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1, participants: P(Guid.NewGuid())));

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeFalse();
    }

    [Fact]
    public async Task Read_DepartmentAdmin_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, departments, _, _) = Build();
        departments.IsDepartmentAdminAsync(Department, caller).Returns(true);

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Read_DelegatesToEdit_WhenEditAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(caller), parentId: 1));

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeTrue();
        await assignments.DidNotReceive().HasDirectParticipationInRootTreeAsync(Arg.Any<int>(), Arg.Any<Guid>());
    }

    [Fact]
    public async Task Read_FallsBackToRootTreeParticipation()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1));
        assignments.HasDirectParticipationInRootTreeAsync(AssignmentId, caller).Returns(true);

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Read_Denied_WhenNoParticipationAnywhere()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments, _) = Build();
        assignments.GetByIdAsync(AssignmentId).Returns(Assignment(creator: P(Guid.NewGuid()), parentId: 1));

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeFalse();
    }
}

public sealed class AssignmentPolicyPrincipalTests
{
    private static ClaimsPrincipal User(Guid? guid = null, int? department = null, bool superAdmin = false)
    {
        var claims = new List<Claim>();
        if (guid is { } g)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, g.ToString()));
        if (department is { } u)
            claims.Add(new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, u.ToString()));
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static (AssignmentAuthorizationService Sut, IDepartmentsRepository Departments, IAssignmentRepository Assignments) Build()
    {
        var departments = Substitute.For<IDepartmentsRepository>();
        var assignments = Substitute.For<IAssignmentRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(departments);
        uow.AssignmentRepository.Returns(assignments);
        uow.PeopleRepository.Returns(Substitute.For<IPeopleRepository>());
        return (new AssignmentAuthorizationService(uow), departments, assignments);
    }

    [Fact]
    public async Task CanEdit_SuperAdmin_IsAllowed_WithoutTouchingRepositories()
    {
        var (sut, departments, assignments) = Build();

        (await sut.CanEditAssignmentAsync(5, User(guid: Guid.NewGuid(), superAdmin: true))).ShouldBeTrue();
        await departments.DidNotReceive().IsDepartmentAdminAsync(Arg.Any<int>(), Arg.Any<Guid>());
        await assignments.DidNotReceive().GetByIdAsync(Arg.Any<int>());
    }

    [Fact]
    public async Task CanRead_SuperAdmin_IsAllowed()
    {
        var (sut, _, _) = Build();

        (await sut.CanReadAttachmentsAsync(5, User(guid: Guid.NewGuid(), superAdmin: true))).ShouldBeTrue();
    }

    [Fact]
    public async Task CanEdit_NoIdentityGuid_IsDenied_WithoutTouchingRepositories()
    {
        var (sut, departments, assignments) = Build();

        (await sut.CanEditAssignmentAsync(5, User(department: 7))).ShouldBeFalse();
        await departments.DidNotReceive().IsDepartmentAdminAsync(Arg.Any<int>(), Arg.Any<Guid>());
        await assignments.DidNotReceive().GetByIdAsync(Arg.Any<int>());
    }
}
