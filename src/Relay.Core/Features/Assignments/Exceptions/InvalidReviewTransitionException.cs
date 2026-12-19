using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Exceptions;

public sealed class InvalidReviewTransitionException(int assignmentId, State currentState, string action)
    : Exception($"Assignment {assignmentId} cannot be {action} from state {currentState}.")
{
    public int AssignmentId { get; } = assignmentId;
    public State CurrentState { get; } = currentState;
    public string Action { get; } = action;
}
