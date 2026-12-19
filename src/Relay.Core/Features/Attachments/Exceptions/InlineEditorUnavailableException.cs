namespace Relay.Core.Features.Attachments.Exceptions;

public class InlineEditorUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
