namespace Relay.Core.Features.Assignments.Exceptions;

public sealed class OpenChildrenException(int assignmentId)
    : Exception($"Assignment {assignmentId} cannot be closed: it has open sub-tasks.")
{
    public int AssignmentId { get; } = assignmentId;
}
