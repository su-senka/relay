namespace Relay.Core.Features.Assignments.Exceptions;

/// <summary>A category or manager function that tasks still use can't be deleted.</summary>
public sealed class LookupInUseException(string message) : InvalidOperationException(message);
