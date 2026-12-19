namespace Relay.Core.Features.Assignments.Contracts.Commands.DeleteAssignment;

public record DeleteAssignmentRequest
{
    public required int Id { get; init; }
}
