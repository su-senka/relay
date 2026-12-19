namespace Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentLock;

public enum LockAction
{
    Lock = 0,

    Unlock = 1,
}

public sealed class ChangeAssignmentLockRequest
{
    public int AssignmentId { get; set; }

    public LockAction Action { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

public sealed class ChangeAssignmentLockResponse
{
    public required bool IsLocked { get; init; }

    public DateTime? LockedAtUtc { get; init; }

    public Guid? LockedByGuid { get; init; }

    /// <summary>
    /// How many people had their pins and notification subscriptions for the subtree dropped,
    /// because the lock has just taken the subtree out of their view. Zero on unlock.
    /// </summary>
    public required int SubscriptionsPurgedForUsers { get; init; }
}
