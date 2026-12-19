namespace Relay.Core.Features.Assignments.Exceptions;

public sealed class ParentMissingDepartmentException(int parentId)
    : InvalidOperationException($"Cannot create a child assignment: parent assignment '{parentId}' has no department assigned.")
{
}
