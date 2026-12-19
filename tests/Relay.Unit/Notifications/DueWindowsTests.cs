using Shouldly;
using Relay.Core.Common.Calendar;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Notifications;

/// <summary>Which deadlines get a reminder on a given day, with the Czech holiday set.</summary>
public sealed class DueWindowsTests
{
    private static readonly WorkingCalendar Czech = new WorkingCalendar(new CalendarOptions { TimeZone = "Europe/Prague", Holidays = HolidaySets.Czech });

    private static readonly int[] Days = [1, 3];
    private static DateOnly D(int m, int d) => new(2026, m, d);

    private static int? Reminder(DateOnly today, DateOnly deadline)
    {
        var hits = DueWindows.For(today, Days, Czech).Where(w => w.Deadlines.Contains(deadline)).ToList();
        hits.Count.ShouldBeLessThanOrEqualTo(1);
        return hits.Count == 0 ? 0 : hits[0].WorkingDays; // 0 = none, null = overdue
    }

    [Theory] // The § 4 table.
    [InlineData(12, 4, 12, 5, 1)]
    [InlineData(12, 4, 12, 6, 1)]
    [InlineData(12, 4, 12, 7, 1)]
    [InlineData(12, 2, 12, 7, 3)]
    [InlineData(12, 7, 12, 8, 1)]
    [InlineData(12, 23, 12, 28, 1)]
    public void Before_the_deadline(int tm, int td, int dm, int dd, int workingDays)
        => Reminder(D(tm, td), D(dm, dd)).ShouldBe(workingDays);

    [Fact]
    public void Nothing_on_a_saturday()
        => DueWindows.For(D(12, 5), Days, Czech).ShouldBeEmpty();

    [Fact]
    public void On_monday_28_december_the_overdue_range_is_wednesday_23_to_sunday_27()
    {
        var overdue = DueWindows.For(D(12, 28), Days, Czech).Single(w => w.IsOverdue).Deadlines;

        overdue.Contains(D(12, 22)).ShouldBeFalse();
        for (var d = 23; d <= 27; d++)
            overdue.Contains(D(12, d)).ShouldBeTrue();
        overdue.Contains(D(12, 28)).ShouldBeFalse();
    }

    [Fact]
    public void Two_days_ahead_is_neither_reminder()
        => Reminder(D(12, 2), D(12, 4)).ShouldBe(0);

    [Fact]
    public void Every_deadline_of_the_year_gets_each_reminder_exactly_once()
    {
        var days = Enumerable.Range(0, 400).Select(i => new DateOnly(2025, 12, 1).AddDays(i)).ToList();
        var counts = new Dictionary<(DateOnly, int?), int>();
        foreach (var today in days)
        foreach (var window in DueWindows.For(today, Days, Czech))
        foreach (var deadline in days.Where(window.Deadlines.Contains))
            counts[(deadline, window.WorkingDays)] = counts.GetValueOrDefault((deadline, window.WorkingDays)) + 1;

        for (var deadline = new DateOnly(2026, 1, 1); deadline.Year == 2026; deadline = deadline.AddDays(1))
        foreach (var kind in new int?[] { 1, 3, null })
            counts.GetValueOrDefault((deadline, kind)).ShouldBe(1, $"{deadline:ddd d.M.} reminder {kind?.ToString() ?? "overdue"}");
    }

    [Fact]
    public void The_overdue_reminder_comes_on_the_first_working_day_after_the_deadline()
    {
        foreach (var deadline in new[] { D(12, 4), D(12, 5), D(12, 6) })
            DueWindows.For(D(12, 7), Days, Czech).Single(w => w.IsOverdue).Deadlines.Contains(deadline).ShouldBeTrue();
        Czech.IsWorkingDay(D(12, 7)).ShouldBeTrue();
    }
}
