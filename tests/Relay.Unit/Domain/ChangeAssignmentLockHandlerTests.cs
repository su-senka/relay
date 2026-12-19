using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentLock;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentLock;
using Relay.Core.Features.Auditing;

namespace Relay.Unit.Domain;

public sealed class ChangeAssignmentLockHandlerTests
{
    private static (ChangeAssignmentLockHandler Sut, Assignment Assignment, IAssignmentRepository Repo) Build(
        bool alreadyLocked = false, int purgedForUsers = 0)
    {
        var assignment = Assignment.Create(
            Guid.NewGuid(), "T", "", 2026, 1, null, null, default, default, 0, default);
        assignment.Id = 5;
        assignment.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        if (alreadyLocked)
            assignment.Lock(Guid.NewGuid(), new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var repo = Substitute.For<IAssignmentRepository>();
        repo.GetByIdWithIncludesAsync(assignment.Id).Returns(assignment);
        repo.GetLockRetainedViewersAsync(Arg.Any<HierarchyId>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        repo.PurgeLockedSubtreeSubscriptionsAsync(
                Arg.Any<HierarchyId>(), Arg.Any<IReadOnlySet<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(purgedForUsers);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(repo);
        uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<IDbContextTransaction>());

        var sut = new ChangeAssignmentLockHandler(
            uow, Substitute.For<ICurrentUserAccessor>(), Substitute.For<IAuditContext>());

        return (sut, assignment, repo);
    }

    private static ChangeAssignmentLockCommand Cmd(LockAction action)
        => new(
            new ChangeAssignmentLockRequest { AssignmentId = 5, Action = action, RowVersion = [1] },
            Guid.NewGuid().ToString());

    [Fact]
    public async Task Lock_LocksTheAssignment_AndPurgesSubscriptionsOfEveryoneItNowHidesItFrom()
    {
        var (sut, assignment, repo) = Build(purgedForUsers: 4);

        var response = await sut.Handle(Cmd(LockAction.Lock), CancellationToken.None);

        assignment.IsLocked.ShouldBeTrue();
        response.IsLocked.ShouldBeTrue();
        response.LockedAtUtc.ShouldBe(assignment.LockedAtUtc);
        response.SubscriptionsPurgedForUsers.ShouldBe(4);

        await repo.Received(1).PurgeLockedSubtreeSubscriptionsAsync(
            assignment.HierarchyPath, Arg.Any<IReadOnlySet<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unlock_ClearsTheLock_AndPurgesNothing()
    {
        var (sut, assignment, repo) = Build(alreadyLocked: true);

        var response = await sut.Handle(Cmd(LockAction.Unlock), CancellationToken.None);

        assignment.IsLocked.ShouldBeFalse();
        response.IsLocked.ShouldBeFalse();
        response.LockedAtUtc.ShouldBeNull();
        response.SubscriptionsPurgedForUsers.ShouldBe(0);

        await repo.DidNotReceive().PurgeLockedSubtreeSubscriptionsAsync(
            Arg.Any<HierarchyId>(), Arg.Any<IReadOnlySet<Guid>>(), Arg.Any<CancellationToken>());
    }
}
