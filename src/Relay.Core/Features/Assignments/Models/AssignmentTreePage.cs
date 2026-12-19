using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Assignments.Models;

/// <summary>
/// One page of the tree of matches: every matching assignment at any
/// level, under its ancestors, paged by top-level assignment so a tree is never split across pages.
/// </summary>
/// <param name="Nodes">Depth first, each tree in the list's order, siblings in the same order.</param>
/// <param name="RootCount">Top-level assignments holding a match: what the paging counts.</param>
/// <param name="RootsTaken">Trees on this page; the next page skips this many more.</param>
/// <param name="MatchCount">Matching assignments in every tree, not only this page's.</param>
public sealed record AssignmentTreePage(
    IReadOnlyList<AssignmentTreeNode> Nodes,
    int RootCount,
    int RootsTaken,
    int MatchCount);

/// <param name="Assignment">
/// Null for an ancestor the reader may not open (under a lock; a top-level task not shared with the
/// department): a placeholder with no name or number that keeps the tree whole.
/// </param>
/// <param name="Matches">The assignment matches the search and filters; false for context.</param>
/// <param name="MatchedInAttachment">The search found it in the name of one of its attachments.</param>
public sealed record AssignmentTreeNode(
    int Id,
    int? ParentId,
    int Depth,
    Assignment? Assignment,
    bool HasChildren,
    bool Matches,
    bool MatchedInAttachment);
