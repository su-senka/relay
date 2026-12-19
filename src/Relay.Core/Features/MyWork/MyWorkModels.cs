using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.MyWork;

// My work: what the repository reads for the page.

/// <summary>A task as a row on My work.</summary>
public sealed record MyWorkTask(
    int Id,
    string Code,
    string Name,
    State State,
    DateTime DateOfExpectedCompletion,
    int PercentFinished,
    bool CanceledByAncestor);

/// <summary>The first rows of a block and how many there are in all.</summary>
public sealed record MyWorkTaskPage(List<MyWorkTask> Items, int Total);

/// <summary>A task's row with when it was opened or changed.</summary>
public sealed record MyWorkRecent(MyWorkTask Task, DateTime AtUtc);

/// <summary>One person's save on a task: the change log rows of one correlation.</summary>
public sealed record ActivityChange(
    MyWorkTask Task, Guid CorrelationId, Guid ActorGuid, DateTime OccurredAtUtc, List<AssignmentChangeKind> Kinds);

/// <summary>A comment on a task; <see cref="CreatedAtUtc"/> already converted from the stored local time.</summary>
public sealed record ActivityComment(MyWorkTask Task, int CommentId, Guid AuthorGuid, DateTime CreatedAtUtc, string Text);
