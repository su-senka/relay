namespace Relay.Core.Features.Assignments.Exceptions;

public sealed class AssignmentStorageIntegrityException : InvalidOperationException
{
    public AssignmentStorageIntegrityException(int assignmentId)
        : base($"Assignment {assignmentId} has no owning DepartmentId set.")
    {
    }

    public AssignmentStorageIntegrityException(int assignmentId, int departmentId)
        : base($"Assignment {assignmentId} owning DepartmentId={departmentId} does not reference an existing Department row.")
    {
    }
}
