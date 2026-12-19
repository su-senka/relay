namespace Relay.Core.Features.Sections.Contracts.Queries.CheckHasAssignments;

public record CheckHasAssignmentsResponse
{
    public bool HasAssignments { get; init; }
}
