namespace Relay.Core.Features.Assignments.Exceptions;

/// <summary>
/// An inline edit started from a value someone has changed since: a 409
/// that carries the current value of each such field, by its request name, so the editor can show it.
/// </summary>
public sealed class AssignmentFieldConflictException(int assignmentId, IReadOnlyDictionary<string, object?> current)
    : Exception($"Assignment {assignmentId}: {string.Join(", ", current.Keys)} changed meanwhile.")
{
    public int AssignmentId { get; } = assignmentId;

    public IReadOnlyDictionary<string, object?> Current { get; } = current;
}
