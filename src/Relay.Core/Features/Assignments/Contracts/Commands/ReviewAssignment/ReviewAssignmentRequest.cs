namespace Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;

public enum ReviewAction
{
    Submit = 0,

    Approve = 1,

    Reject = 2,
}

public sealed class ReviewAssignmentRequest
{
    public int Id { get; set; }

    public ReviewAction Action { get; set; }

    public string? Note { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
