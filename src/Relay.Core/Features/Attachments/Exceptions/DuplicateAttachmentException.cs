namespace Relay.Core.Features.Attachments.Exceptions;

public sealed class DuplicateAttachmentException(string message) : InvalidOperationException(message);
