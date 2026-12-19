namespace Relay.Core.Features.Assignments.Contracts.Queries.GetAssignmentById;

public record GetAssignmentByIdResponse
{
    public required AssignmentResponse Assignment { get; init; }
}
