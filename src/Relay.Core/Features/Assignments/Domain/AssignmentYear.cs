using System.Linq.Expressions;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Domain;

public static class AssignmentYear
{
    /// <summary>
    /// The tasks that show under a selected year: those created in it, plus every task whose run
    /// (start to close, or to the later of the deadline and today while open) touches it
    ///. A transferred original is left out of the other years: its copy
    /// (Carry over to the next year) stands in for it. The number keeps the creation year.
    /// <paramref name="now"/> is the clock of the "Overdue" cut-off.
    /// </summary>
    public static Expression<Func<Assignment, bool>> RunsIn(int year, DateTime now)
    {
        var from = new DateTime(year, 1, 1);
        var to = from.AddYears(1);
        var yearHasBegun = now >= from; // evaluated here, goes to SQL as a constant
        return a => a.Year == year
            || (!a.IsTransfered
                && a.DateStarted < to
                && (((a.State == State.Completed || a.State == State.Canceled)
                        && (a.DateClosed ?? a.DateOfExpectedCompletion) >= from)
                    || (a.State != State.Completed && a.State != State.Canceled
                        && (a.DateOfExpectedCompletion >= from || yearHasBegun))));
    }
}
