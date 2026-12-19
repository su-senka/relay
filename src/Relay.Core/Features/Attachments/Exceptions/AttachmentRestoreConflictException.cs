namespace Relay.Core.Features.Attachments.Exceptions;

/// <summary>A deleted attachment cannot come back; the message says why. The API answers 409.</summary>
public sealed class AttachmentRestoreConflictException(string message) : InvalidOperationException(message);
