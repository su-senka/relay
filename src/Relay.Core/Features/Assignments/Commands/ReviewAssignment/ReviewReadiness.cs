using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Commands.ReviewAssignment;

/// <summary>
/// Whether an assignment can be sent for review now, regardless of who asks: it is Ongoing, and
/// either all its sub-tasks are Completed or Canceled or, without sub-tasks, it is at 100 %.
/// The review command enforces it and the detail reports it, so the two cannot drift.
/// </summary>
public static class ReviewReadiness
{
    public static async Task<bool> CanBeSubmittedAsync(IAssignmentRepository assignments, Assignment assignment)
    {
        if (assignment.State != State.Ongoing)
            return false;

        if (await assignments.HasChildrenAsync(assignment.Id))
            return !await assignments.AnyOpenSubordinatesAsync(assignment.Id);

        return assignment.PercentFinished == 100;
    }
}
