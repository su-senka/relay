using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Unit.Authorization;

/// <summary>
/// The read gate behind assignment detail and attachment access. Under a lock, involvement
/// anywhere in the root tree stops being enough - only the node and its ancestors count.
/// </summary>
public sealed class AuthorizeAssignmentReadLockTests
{
    private const int Department = 7;
    private const int AssignmentId = 5;

    private static (AssignmentAuthorizationService Sut, IDepartmentsRepository Departments, IAssignmentRepository Assignments) Build()
    {
        var departments = Substitute.For<IDepartmentsRepository>();
        var assignments = Substitute.For<IAssignmentRepository>();
        var people = Substitute.For<IPeopleRepository>();

        // Uninvolved by default: not the creator, not responsible, no participants.
        var assignment = Assignment.Create(
            Guid.NewGuid(), "n", "", 2026, 1, parentId: 1, categoryId: null,
            dateStarted: default, dateOfExpectedCompletion: default, percentFinished: 0, dateCreated: default);
        assignment.Id = AssignmentId;
        assignment.CreatedBy = new Person { GUID = assignment.CreatedByGuid };
        assignments.GetByIdAsync(AssignmentId).Returns(assignment);

        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(departments);
        uow.AssignmentRepository.Returns(assignments);
        uow.PeopleRepository.Returns(people);

        return (new AssignmentAuthorizationService(uow), departments, assignments);
    }

    [Fact]
    public async Task Unlocked_RootTreeParticipation_IsEnough()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments) = Build();
        assignments.IsUnderLockAsync(AssignmentId, Arg.Any<CancellationToken>()).Returns(false);
        assignments.HasDirectParticipationInRootTreeAsync(AssignmentId, caller).Returns(true);

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Locked_RootTreeParticipationAlone_IsDenied()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments) = Build();
        assignments.IsUnderLockAsync(AssignmentId, Arg.Any<CancellationToken>()).Returns(true);
        assignments.HasDirectParticipationInRootTreeAsync(AssignmentId, caller).Returns(true);
        assignments.HasDirectParticipationInAncestorChainAsync(AssignmentId, caller, Arg.Any<CancellationToken>()).Returns(false);

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeFalse();
    }

    [Fact]
    public async Task Locked_AncestorChainParticipation_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, assignments) = Build();
        assignments.IsUnderLockAsync(AssignmentId, Arg.Any<CancellationToken>()).Returns(true);
        assignments.HasDirectParticipationInAncestorChainAsync(AssignmentId, caller, Arg.Any<CancellationToken>()).Returns(true);

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Locked_DepartmentAdmin_StillBypasses_WithoutEvenCheckingTheLock()
    {
        // Decision: department admins keep their bypass. Flip this test if that is ever revisited.
        var caller = Guid.NewGuid();
        var (sut, departments, assignments) = Build();
        departments.IsDepartmentAdminAsync(Department, caller).Returns(true);

        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeTrue();
        await assignments.DidNotReceive().IsUnderLockAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}
