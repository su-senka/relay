namespace Relay.Core.Features.Assignments.Exceptions;

public sealed class MissingCreatorDepartmentException(Guid creatorGuid)
    : InvalidOperationException($"Cannot create a root assignment: creator '{creatorGuid}' has no department assigned.")
{
}
