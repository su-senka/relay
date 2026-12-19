namespace Relay.Core.Features.Assignments.Exceptions;

public sealed class CannotUnsharePrimaryDepartmentException : InvalidOperationException
{
    public CannotUnsharePrimaryDepartmentException(int assignmentId, int departmentId)
        : base($"Department {departmentId} is the primary department of assignment {assignmentId} and cannot be unshared.")
    {
    }
}
