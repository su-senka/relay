namespace Relay.Core.Features.Assignments.Exceptions;

public sealed class AssignmentConcurrencyException(int assignmentId, Exception inner)
    : Exception(
        $"Assignment {assignmentId} was modified by another user while you were editing it. " +
        "Please reload the assignment and apply your changes again.",
        inner)
{
    public int AssignmentId { get; } = assignmentId;
}
