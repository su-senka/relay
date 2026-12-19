namespace Relay.Core.Features.Assignments.Exceptions;

/// <summary>
/// The assignment sits under a canceled one: a sub-task the cascade canceled cannot be reopened on
/// its own, and no sub-task can be created under a canceled task.
/// </summary>
public sealed class AncestorCanceledException(int assignmentId)
    : Exception($"Assignment {assignmentId}: the parent assignment is canceled.")
{
    public int AssignmentId { get; } = assignmentId;
}
