namespace Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;

public sealed class ChangeAssignmentSharingResponse
{
    public required IReadOnlyList<int> DepartmentIds { get; init; }
}
