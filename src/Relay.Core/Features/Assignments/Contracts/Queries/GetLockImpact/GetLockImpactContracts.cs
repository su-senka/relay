namespace Relay.Core.Features.Assignments.Contracts.Queries.GetLockImpact;

/// <summary>
/// The pre-lock disclosure, and the authoring-time answer to "who can see this?".
/// </summary>
public sealed class GetLockImpactResponse
{
    public required int AssignmentId { get; init; }

    public required bool IsLocked { get; init; }

    /// <summary>People who can see the subtree today and would not once it is locked.</summary>
    public required int ViewersLosingVisibility { get; init; }

    /// <summary>
    /// People a lock does not hide it from: everyone involved in the subtree or above it, their
    /// deputies, and the admins of the departments it is shared to. Super-admins also retain visibility
    /// but hold a token role with no database representation, so they are not counted here.
    /// </summary>
    public required int ViewersRetainingVisibility { get; init; }

    /// <summary>How many assignments the lock would cover - the node plus its descendants.</summary>
    public required int AssignmentsInSubtree { get; init; }
}
