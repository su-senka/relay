namespace Relay.Core.Features.Assignments.Exceptions;

/// <summary>
/// A sub-task is added, or reopened, while its parent is not in progress (Ongoing): a parent in review
/// or done would be left with open work.
/// </summary>
public sealed class ParentNotOngoingException(int assignmentId)
    : Exception($"Assignment {assignmentId}: the parent assignment is not in progress.")
{
    public int AssignmentId { get; } = assignmentId;
}
