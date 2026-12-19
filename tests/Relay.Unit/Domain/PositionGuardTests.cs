using FluentValidation;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Validation;

namespace Relay.Unit.Domain;

public sealed class PositionGuardTests
{
    private const int DepartmentId = 4;

    private static IPositionsRepository Repo(Position? function)
    {
        var repo = Substitute.For<IPositionsRepository>();
        repo.FindAsync(Arg.Any<int>()).Returns(function);
        return repo;
    }

    private static Position Function(int departmentId) =>
        new() { Id = 9, DepartmentId = departmentId, ManagerGuid = Guid.NewGuid(), Abbreviation = "CFO", PositionName = "Chief Financial Officer" };

    [Fact]
    public async Task TopLevel_FunctionOfTheOwnDepartment_IsAccepted()
    {
        var function = Function(DepartmentId);
        (await PositionGuard.LoadForAsync(Repo(function), 9, isTopLevel: true, DepartmentId)).ShouldBe(function);
    }

    [Fact]
    public async Task SubTask_IsRejected()
    {
        var ex = await Should.ThrowAsync<ValidationException>(
            PositionGuard.LoadForAsync(Repo(Function(DepartmentId)), 9, isTopLevel: false, DepartmentId));
        ex.Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.PositionTopLevelOnly);
    }

    [Fact]
    public async Task FunctionOfAnotherDepartment_IsRejected()
    {
        var ex = await Should.ThrowAsync<ValidationException>(
            PositionGuard.LoadForAsync(Repo(Function(departmentId: 5)), 9, isTopLevel: true, DepartmentId));
        ex.Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.PositionOtherDepartment);
    }

    [Fact]
    public async Task MissingFunction_IsRejected()
    {
        var ex = await Should.ThrowAsync<ValidationException>(
            PositionGuard.LoadForAsync(Repo(null), 9, isTopLevel: true, DepartmentId));
        ex.Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.PositionNotFound);
    }

    [Fact]
    public void Entity_RefusesAFunctionBelowTheTopLevel()
    {
        var sub = Assignment.Create(
            createdByGuid: Guid.NewGuid(), name: "n", description: "", year: 2026, level: 2, parentId: 1,
            categoryId: null, dateStarted: default, dateOfExpectedCompletion: default, percentFinished: 0,
            dateCreated: default);

        Should.Throw<InvalidOperationException>(() => sub.SetPosition(9));
        sub.SetPosition(null);
        sub.PositionId.ShouldBeNull();
    }
}
