using Microsoft.EntityFrameworkCore.Storage;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;

namespace Relay.Unit.Domain;

public sealed class ReviewAssignmentHandlerTests
{
    private static (ReviewAssignmentHandler Sut, IAssignmentRepository Repo) Build(Assignment assignment,
        bool hasChildren = false, bool hasUnclosedChildren = false)
    {
        var repo = Substitute.For<IAssignmentRepository>();
        repo.GetByIdWithIncludesAsync(assignment.Id).Returns(assignment);
        repo.AnySubordinatesAsync(assignment.Id).Returns(hasChildren);
        repo.AnyUnclosedSubsAsync(assignment.Id).Returns(hasUnclosedChildren);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(repo);
        uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<IDbContextTransaction>());

        var currentUser = Substitute.For<ICurrentUserAccessor>();
        var auditContext = Substitute.For<IAuditContext>();

        return (new ReviewAssignmentHandler(uow, currentUser, auditContext), repo);
    }

    private static Assignment AssignmentWith(State state, int percent)
    {
        var assignment = Assignment.Create(
            createdByGuid: Guid.NewGuid(), name: "T", description: "", year: 2026, level: 1,
            parentId: null, categoryId: null, dateStarted: default, dateOfExpectedCompletion: default,
            percentFinished: percent, dateCreated: default);
        assignment.Id = 5;
        assignment.AssignCode("26001");
        assignment.ChangeState(state, null);
        return assignment;
    }

    private static ReviewAssignmentCommand Cmd(ReviewAction action) =>
        new(new ReviewAssignmentRequest { Id = 5, Action = action, RowVersion = [1] }, Guid.NewGuid().ToString());

    [Fact]
    public async Task Submit_LeafAt100_TransitionsToInReview()
    {
        var assignment = AssignmentWith(State.Ongoing, 100);
        var (sut, _) = Build(assignment, hasChildren: false);

        var response = await sut.Handle(Cmd(ReviewAction.Submit), CancellationToken.None);

        assignment.State.ShouldBe(State.InReview);
        response.NewState.ShouldBe(AssignmentState.InReview);
    }

    [Fact]
    public async Task Submit_LeafBelow100_Throws()
    {
        var assignment = AssignmentWith(State.Ongoing, 60);
        var (sut, _) = Build(assignment, hasChildren: false);

        await Should.ThrowAsync<InvalidReviewTransitionException>(
            () => sut.Handle(Cmd(ReviewAction.Submit), CancellationToken.None));
        assignment.State.ShouldBe(State.Ongoing);
    }

    [Fact]
    public async Task Submit_ParentWithUnclosedChildren_Throws()
    {
        var assignment = AssignmentWith(State.Ongoing, 100);
        var (sut, _) = Build(assignment, hasChildren: true, hasUnclosedChildren: true);

        await Should.ThrowAsync<InvalidReviewTransitionException>(
            () => sut.Handle(Cmd(ReviewAction.Submit), CancellationToken.None));
    }

    [Fact]
    public async Task Submit_ParentWithAllChildrenClosed_TransitionsToInReview()
    {
        var assignment = AssignmentWith(State.Ongoing, 100);
        var (sut, _) = Build(assignment, hasChildren: true, hasUnclosedChildren: false);

        await sut.Handle(Cmd(ReviewAction.Submit), CancellationToken.None);

        assignment.State.ShouldBe(State.InReview);
    }

    [Fact]
    public async Task Approve_FromInReview_CompletesAndSetsDateClosed()
    {
        var assignment = AssignmentWith(State.InReview, 100);
        var (sut, _) = Build(assignment);

        var response = await sut.Handle(Cmd(ReviewAction.Approve), CancellationToken.None);

        assignment.State.ShouldBe(State.Completed);
        assignment.DateClosed.ShouldNotBeNull();
        response.NewState.ShouldBe(AssignmentState.Completed);
    }

    [Fact]
    public async Task Approve_FromOngoing_Throws()
    {
        var assignment = AssignmentWith(State.Ongoing, 100);
        var (sut, _) = Build(assignment);

        await Should.ThrowAsync<InvalidReviewTransitionException>(
            () => sut.Handle(Cmd(ReviewAction.Approve), CancellationToken.None));
    }

    [Fact]
    public async Task Reject_FromInReview_ReturnsToOngoing_AndClearsDateClosed()
    {
        var assignment = AssignmentWith(State.InReview, 100);
        assignment.ChangeState(assignment.State, DateTime.UtcNow);
        var (sut, _) = Build(assignment);

        var response = await sut.Handle(Cmd(ReviewAction.Reject), CancellationToken.None);

        assignment.State.ShouldBe(State.Ongoing);
        assignment.DateClosed.ShouldBeNull();
        response.NewState.ShouldBe(AssignmentState.Ongoing);
    }

    [Fact]
    public async Task Reject_FromOngoing_Throws()
    {
        var assignment = AssignmentWith(State.Ongoing, 100);
        var (sut, _) = Build(assignment);

        await Should.ThrowAsync<InvalidReviewTransitionException>(
            () => sut.Handle(Cmd(ReviewAction.Reject), CancellationToken.None));
    }
}
