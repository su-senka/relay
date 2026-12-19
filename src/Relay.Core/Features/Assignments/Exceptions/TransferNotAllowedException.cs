namespace Relay.Core.Features.Assignments.Exceptions;

/// <summary>
/// The assignment cannot move to the next year: it is there already, or it is a sub-task whose
/// parent has no live copy there to go under. The message is written for people.
/// </summary>
public sealed class TransferNotAllowedException(int assignmentId, string message) : Exception(message)
{
    public int AssignmentId { get; } = assignmentId;
}
