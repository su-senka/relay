using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Unit.Authorization;

/// <summary>
/// Under a lock a position holder of the department no longer edits or reads a top-level task by that role alone;
/// only the task's own position holder keeps it.
/// </summary>
public sealed class AuthorizeAssignmentEditLockTests
{
    private const int Department = 7;
    private const int AssignmentId = 5;

    private static (AssignmentAuthorizationService Sut, IAssignmentRepository Assignments, IPeopleRepository People) Build()
    {
        var departments = Substitute.For<IDepartmentsRepository>();
        var assignments = Substitute.For<IAssignmentRepository>();
        var people = Substitute.For<IPeopleRepository>();

        var assignment = Assignment.Create(
            Guid.NewGuid(), "n", "", 2026, 1, parentId: null, categoryId: null,
            dateStarted: default, dateOfExpectedCompletion: default, percentFinished: 0, dateCreated: default);
        assignment.Id = AssignmentId;
        assignment.CreatedBy = new Person { GUID = assignment.CreatedByGuid };
        assignments.GetByIdAsync(AssignmentId).Returns(assignment);

        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(departments);
        uow.AssignmentRepository.Returns(assignments);
        uow.PeopleRepository.Returns(people);

        return (new AssignmentAuthorizationService(uow), assignments, people);
    }

    [Fact]
    public async Task Locked_a_department_manager_who_is_not_the_own_functionary_neither_edits_nor_reads()
    {
        var caller = Guid.NewGuid();
        var (sut, assignments, people) = Build();
        people.IsPersonManagerOrDeputyAsync(caller, Department).Returns(true);
        assignments.IsUnderLockAsync(AssignmentId, Arg.Any<CancellationToken>()).Returns(true);
        assignments.IsRootSolverOrFunctionHolderAsync(caller, AssignmentId).Returns(false);
        assignments.HasDirectParticipationInAncestorChainAsync(AssignmentId, caller, Arg.Any<CancellationToken>()).Returns(false);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeFalse();
        (await sut.AuthorizeAssignmentRead(AssignmentId, Department, caller)).ShouldBeFalse();
    }

    [Fact]
    public async Task Unlocked_a_department_manager_still_edits_a_top_level_task()
    {
        var caller = Guid.NewGuid();
        var (sut, assignments, people) = Build();
        people.IsPersonManagerOrDeputyAsync(caller, Department).Returns(true);
        assignments.IsUnderLockAsync(AssignmentId, Arg.Any<CancellationToken>()).Returns(false);
        assignments.IsRootSolverOrFunctionHolderAsync(caller, AssignmentId).Returns(false);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }

    [Fact]
    public async Task Locked_the_own_functionary_still_edits()
    {
        var caller = Guid.NewGuid();
        var (sut, assignments, people) = Build();
        people.IsPersonManagerOrDeputyAsync(caller, Department).Returns(true);
        assignments.IsUnderLockAsync(AssignmentId, Arg.Any<CancellationToken>()).Returns(true);
        assignments.IsRootSolverOrFunctionHolderAsync(caller, AssignmentId).Returns(true);

        (await sut.AuthorizeAssignmentEdit(AssignmentId, Department, caller)).ShouldBeTrue();
    }
}
