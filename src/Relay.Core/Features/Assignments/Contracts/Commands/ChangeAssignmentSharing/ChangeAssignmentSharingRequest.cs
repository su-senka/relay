namespace Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;

public enum SharingAction
{
    Share = 0,

    Unshare = 1,
}

public sealed class ChangeAssignmentSharingRequest
{
    public int AssignmentId { get; set; }

    public int DepartmentId { get; set; }

    public SharingAction Action { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
