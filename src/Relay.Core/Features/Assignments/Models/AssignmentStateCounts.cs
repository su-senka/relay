namespace Relay.Core.Features.Assignments.Models;

/// <summary>
/// How many assignments match the list filters, per state. <see cref="Overdue"/> is a subset of
/// <see cref="Ongoing"/> (ongoing and past the deadline), exactly as the "Overdue" filter selects.
/// </summary>
public sealed record AssignmentStateCounts(int Total, int Ongoing, int InReview, int Overdue, int Completed, int Canceled);
