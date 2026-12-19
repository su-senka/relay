namespace Relay.Core.Contracts.FileStorage.Exceptions;

public sealed class StorageProvisioningException(
    string message,
    int? assignmentId,
    string folder,
    string? correlationId = null,
    Exception? innerException = null)
    : InvalidOperationException(message, innerException)
{
    public int? AssignmentId { get; } = assignmentId;
    public string Folder { get; } = folder;
    public string? CorrelationId { get; } = correlationId;
}
