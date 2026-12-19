using System.ComponentModel.DataAnnotations;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;

namespace Relay.Core.Features.Assignments.Contracts.Queries.ListAssignmentsTree;

/// <summary>
/// One page of the tree of matches, depth first: each row follows its
/// parent, siblings in the list's order.
/// </summary>
/// <param name="Count">Top-level assignments holding a match: what the paging counts.</param>
/// <param name="RootsTaken">Trees on this page; the next page skips this many more.</param>
/// <param name="MatchCount">Matching assignments in every tree, not only this page's.</param>
public record ListAssignmentsTreeResponse(
    List<ListAssignmentsTreeRowResponse> Results,
    int Count,
    int RootsTaken,
    int MatchCount);

public class ListAssignmentsTreeRowResponse : ListAssignmentsAssignmentResponse
{
    /// <summary>0 for a top-level assignment.</summary>
    public int Depth { get; set; }

    /// <summary>The row matches the search and filters; false for an ancestor shown for context.</summary>
    public bool Matches { get; set; }

    /// <summary>An ancestor the reader may not open: only its place in the tree, no number or name.</summary>
    public bool Hidden { get; set; }

    /// <summary>The search found it in its description only, not in its name or number.</summary>
    public bool MatchedInDescription { get; set; }

    /// <summary>The search found it in an attachment's name only, not in its name or number.</summary>
    public bool MatchedInAttachment { get; set; }
}

/// <summary>The children of several assignments at once: one level of the tree opened or closed.</summary>
public class GetChildrenOfRequest
{
    /// <summary>At most 500 parents; a level wider than that is opened in parts.</summary>
    [Required, MaxLength(500)]
    public List<int> Ids { get; set; } = [];

    /// <summary>The department whose list is open; null on Personal view.</summary>
    public int? DepartmentId { get; set; }
}
