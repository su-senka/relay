using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;

public sealed class ReviewAssignmentResponse
{
    public required AssignmentState NewState { get; init; }
}
