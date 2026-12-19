using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;

/// <summary>
/// One field of an inline edit: the value the editor started from and
/// the one it saves. The save goes through only while the field still holds <see cref="From"/> (or
/// already holds <see cref="To"/>); a change someone made to another field never blocks it.
/// </summary>
public sealed record FieldChange<T>(T From, T To);

/// <summary>
/// The detail page's fields, each sent only when it changes. <see cref="Note"/> is the optional
/// "Change note", recorded with the change.
/// </summary>
public sealed class PatchAssignmentRequest
{
    public FieldChange<string>? Name { get; init; }
    public FieldChange<string>? Description { get; init; }
    /// <summary>Ongoing ↔ Canceled only: In review and Completed come from the review.</summary>
    public FieldChange<AssignmentState>? State { get; init; }
    public FieldChange<DateTime>? DateStarted { get; init; }
    public FieldChange<DateTime>? DateOfExpectedCompletion { get; init; }
    public FieldChange<int>? PercentFinished { get; init; }
    public FieldChange<int?>? CategoryId { get; init; }
    /// <summary>Top level only.</summary>
    public FieldChange<int?>? PositionId { get; init; }
    /// <summary>The Responsible, below the top level only.</summary>
    public FieldChange<Guid?>? ResponsibleGuid { get; init; }
    public string? Note { get; init; }
}

/// <summary>Coworker or Informed gains a person; the Solver is set with <see cref="SetSolverRequest"/>.</summary>
public sealed record AddPersonRequest(Guid Guid, Relationship Role);

public sealed record SetSolverRequest(Guid Guid);

public sealed record AddTagRequest(string Name);

public sealed record AddSectionRequest(int SectionId);

/// <summary>Every inline edit answers with the task as it now is, its new row version included.</summary>
/// <param name="AddedInformed">People a Description save added as Informed by mentioning them, for the toast.</param>
public sealed record InlineEditResponse(byte[] RowVersion, AssignmentDetail Detail, IReadOnlyList<string>? AddedInformed = null);
