namespace Relay.Core.Extensions;

public sealed class MissingIdentityClaimException(string message, Exception? innerException = null)
    : Exception(message, innerException);
