namespace Relay.Core.Features.Assignments.Contracts.Queries.CountChildrenOwnedBy;

/// <summary>
/// Direct sub-tasks whose Responsible is the given person: how many there are,
/// and how many of them the caller may change.
/// </summary>
public sealed record ChildrenOwnedByResponse(int Count, int Changeable);
