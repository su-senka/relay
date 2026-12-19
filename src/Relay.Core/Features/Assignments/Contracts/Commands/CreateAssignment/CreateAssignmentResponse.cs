namespace Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;

public record CreateAssignmentResponse
{
    public required int Id { get; init; }

    /// <summary>People added as Informed because the Description mentioned them.</summary>
    public IReadOnlyList<string> AddedInformed { get; init; } = [];
}
