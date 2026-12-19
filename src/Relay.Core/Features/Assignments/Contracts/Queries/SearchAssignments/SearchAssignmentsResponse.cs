namespace Relay.Core.Features.Assignments.Contracts.Queries.SearchAssignments;

public record SearchAssignmentsResponse
{
    public required IReadOnlyList<AssignmentResponse> Assignments { get; init; }
}
