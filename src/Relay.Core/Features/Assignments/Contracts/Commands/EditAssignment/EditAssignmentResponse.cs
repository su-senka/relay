namespace Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment;

public record EditAssignmentResponse
{
    public EditResultType ResultType { get; init; }
}

public enum EditResultType
{
    NoChangesMade = 0,
    Success = 1
}
