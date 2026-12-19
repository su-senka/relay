using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Auditing;

namespace Relay.Unit.Domain;

public sealed class AssignmentLockTests
{
    private static Assignment New()
    {
        var assignment = Assignment.Create(
            Guid.NewGuid(), "T", "", 2026, 1, null, null, default, default, 0, default);
        assignment.Id = 7;
        return assignment;
    }

    [Fact]
    public void Lock_RecordsWhoAndWhen_AndRaisesLockedEvent()
    {
        var assignment = New();
        var actor = Guid.NewGuid();
        var whenUtc = new DateTime(2026, 9, 27, 10, 0, 0, DateTimeKind.Utc);

        assignment.Lock(actor, whenUtc);

        assignment.IsLocked.ShouldBeTrue();
        assignment.LockedAtUtc.ShouldBe(whenUtc);
        assignment.LockedByGuid.ShouldBe(actor);

        var raised = assignment.DomainEvents.OfType<AssignmentLocked>().ShouldHaveSingleItem();
        raised.AssignmentId.ShouldBe(7);
        raised.LockedByGuid.ShouldBe(actor);
        raised.LockedAtUtc.ShouldBe(whenUtc);
    }

    [Fact]
    public void Lock_IsIdempotent_AndKeepsTheOriginalLocker()
    {
        var assignment = New();
        var first = Guid.NewGuid();
        var firstWhen = new DateTime(2026, 9, 27, 10, 0, 0, DateTimeKind.Utc);
        assignment.Lock(first, firstWhen);

        assignment.Lock(Guid.NewGuid(), firstWhen.AddHours(1));

        assignment.LockedByGuid.ShouldBe(first);
        assignment.LockedAtUtc.ShouldBe(firstWhen);
        assignment.DomainEvents.OfType<AssignmentLocked>().Count().ShouldBe(1);
    }

    [Fact]
    public void Unlock_ClearsLockState_AndCarriesThePreviousLockTime()
    {
        var assignment = New();
        var lockedAt = new DateTime(2026, 9, 27, 10, 0, 0, DateTimeKind.Utc);
        assignment.Lock(Guid.NewGuid(), lockedAt);
        assignment.ClearDomainEvents();

        var unlocker = Guid.NewGuid();
        var unlockedAt = lockedAt.AddDays(3);
        assignment.Unlock(unlocker, unlockedAt);

        assignment.IsLocked.ShouldBeFalse();
        assignment.LockedAtUtc.ShouldBeNull();
        assignment.LockedByGuid.ShouldBeNull();

        var raised = assignment.DomainEvents.OfType<AssignmentUnlocked>().ShouldHaveSingleItem();
        raised.UnlockedByGuid.ShouldBe(unlocker);
        raised.UnlockedAtUtc.ShouldBe(unlockedAt);
        raised.PreviouslyLockedAtUtc.ShouldBe(lockedAt);
    }

    [Fact]
    public void Unlock_OnAnUnlockedAssignment_IsANoOp()
    {
        var assignment = New();

        assignment.Unlock(Guid.NewGuid(), DateTime.UtcNow);

        assignment.IsLocked.ShouldBeFalse();
        assignment.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void LockEvents_DoNotEmitEditNotifications()
    {
        // Telling the parent chain that a lock happened would defeat the case it exists for.
        new AssignmentLocked(7, Guid.NewGuid(), DateTime.UtcNow).EmitsEditNotification.ShouldBeFalse();
        new AssignmentUnlocked(7, Guid.NewGuid(), DateTime.UtcNow, DateTime.UtcNow).EmitsEditNotification.ShouldBeFalse();
    }
}
