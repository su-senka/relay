using Relay.Core.Common.Calendar;

namespace Relay.Core.Features.Notifications;

/// <summary>Deadlines after <see cref="FromExclusive"/> up to and including <see cref="ToInclusive"/>.</summary>
public readonly record struct DeadlineRange(DateOnly FromExclusive, DateOnly ToInclusive)
{
    public bool Contains(DateOnly deadline) => deadline > FromExclusive && deadline <= ToInclusive;
}

/// <summary>One reminder kind of one day's run: <see cref="WorkingDays"/> before the deadline, or overdue (null).</summary>
public sealed record DueWindow(int? WorkingDays, DeadlineRange Deadlines)
{
    public bool IsOverdue => WorkingDays is null;
}

/// <summary>
/// Which deadlines get a reminder on a given day. Nothing on a day off. With
/// W0 = today and Wk = k working days later, the n-day reminder covers W(n−1) &lt; D ≤ Wn: n working days from today
/// up to the deadline, today counted and the deadline day not. The overdue one covers PreviousWorkingDay(today) ≤
/// D &lt; today, so it comes once, on the first working day after the deadline. Deadlines on a weekend or a
/// holiday get each reminder once too; the deadline itself never moves.
/// </summary>
public static class DueWindows
{
    public static IReadOnlyList<DueWindow> For(DateOnly today, IEnumerable<int> daysBefore, IWorkingCalendar calendar)
    {
        if (!calendar.IsWorkingDay(today))
            return [];

        var windows = daysBefore.Distinct().Order()
            .Select(n => new DueWindow(n, new DeadlineRange(
                calendar.AddWorkingDays(today, n - 1), calendar.AddWorkingDays(today, n))))
            .ToList();

        windows.Add(new DueWindow(null, new DeadlineRange(
            calendar.PreviousWorkingDay(today).AddDays(-1), today.AddDays(-1))));
        return windows;
    }
}
