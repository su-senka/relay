using Relay.Core.Domain.Enums;
using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.MyWork;

// My work: the page in one answer, every block for the chosen year.

public sealed class MyWorkResponse
{
    /// <summary>"My work in progress": Ongoing where I am Solver or Coworker, earliest deadline first.</summary>
    public required MyWorkBlockResponse InProgress { get; init; }

    /// <summary>"Waiting for me": In review where I am named to approve.</summary>
    public required MyWorkBlockResponse AwaitingMe { get; init; }

    /// <summary>"Recent" › "Viewed": last opened first.</summary>
    public required List<MyWorkRecentResponse> Viewed { get; init; }

    /// <summary>"Recent" › "Edited by me": last changed first.</summary>
    public required List<MyWorkRecentResponse> ChangedByMe { get; init; }

    /// <summary>"Activity": changes and comments by others on my tasks in the last <see cref="GetMyWorkHandler.ActivityDays"/> days.</summary>
    public required List<MyWorkActivityResponse> Activity { get; init; }

    /// <summary>"Pinned" of the year.</summary>
    public required List<MyWorkTaskResponse> Pinned { get; init; }
}

public sealed class MyWorkBlockResponse
{
    public required List<MyWorkTaskResponse> Items { get; init; }

    /// <summary>All there are; more than <see cref="Items"/> means the page links to the full list.</summary>
    public required int Total { get; init; }
}

public sealed class MyWorkTaskResponse
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public AssignmentState State { get; init; }
    public DateTime DateOfExpectedCompletion { get; init; }
    public int PercentFinished { get; init; }
    public bool CanceledByAncestor { get; init; }
}

public sealed class MyWorkRecentResponse
{
    public required MyWorkTaskResponse Task { get; init; }
    public required DateTime AtUtc { get; init; }
}

/// <summary>One save by someone else (<see cref="Kinds"/>) or one comment (<see cref="Comment"/>).</summary>
public sealed class MyWorkActivityResponse
{
    public required MyWorkTaskResponse Task { get; init; }
    public required PersonResponse Actor { get; init; }
    public required DateTime AtUtc { get; init; }

    /// <summary>What the save did, as history names it (<c>AssignmentChangeKind</c>); empty for a comment.</summary>
    public required List<string> Kinds { get; init; }

    /// <summary>The comment's start as plain text; null for a change.</summary>
    public string? Comment { get; init; }
}
