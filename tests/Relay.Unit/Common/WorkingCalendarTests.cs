using Shouldly;
using Relay.Core.Common.Calendar;

namespace Relay.Unit.Common;

public sealed class WorkingCalendarTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static readonly WorkingCalendar Czech = new(new CalendarOptions { Holidays = HolidaySets.Czech });

    [Theory]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2028, 4, 16)]
    public void Easter_Sunday(int year, int month, int day)
        => HolidaySets.EasterSunday(year).ShouldBe(D(year, month, day));

    [Theory]
    [InlineData(2026, 4, 3)]   // Good Friday
    [InlineData(2026, 4, 6)]   // Easter Monday
    [InlineData(2026, 11, 17)]
    [InlineData(2027, 10, 28)]
    [InlineData(2026, 12, 24)]
    public void Czech_holidays(int y, int m, int d)
    {
        Czech.IsHoliday(D(y, m, d)).ShouldBeTrue();
        Czech.IsWorkingDay(D(y, m, d)).ShouldBeFalse();
    }

    [Fact]
    public void A_weekend_is_no_working_day_and_an_ordinary_weekday_is()
    {
        Czech.IsWorkingDay(D(2026, 12, 5)).ShouldBeFalse();
        Czech.IsWorkingDay(D(2026, 12, 6)).ShouldBeFalse();
        Czech.IsWorkingDay(D(2026, 12, 2)).ShouldBeTrue();
        Czech.IsHoliday(D(2026, 4, 5)).ShouldBeFalse(); // Easter Sunday is a Sunday, not a holiday of its own
    }

    [Fact]
    public void Next_and_previous_skip_weekends_and_christmas()
    {
        Czech.NextWorkingDay(D(2026, 12, 4)).ShouldBe(D(2026, 12, 7));
        Czech.NextWorkingDay(D(2026, 12, 23)).ShouldBe(D(2026, 12, 28));
        Czech.PreviousWorkingDay(D(2026, 12, 28)).ShouldBe(D(2026, 12, 23));
    }

    [Fact]
    public void Adding_working_days()
    {
        Czech.AddWorkingDays(D(2026, 12, 2), 0).ShouldBe(D(2026, 12, 2));
        Czech.AddWorkingDays(D(2026, 12, 2), 3).ShouldBe(D(2026, 12, 7));
        Should.Throw<ArgumentOutOfRangeException>(() => Czech.AddWorkingDays(D(2026, 12, 2), -1));
    }

    [Fact]
    public void The_default_is_monday_to_friday_with_no_holidays()
    {
        var calendar = WorkingCalendar.Default;
        calendar.TimeZone.ShouldBe(TimeZoneInfo.Utc);
        calendar.IsWorkingDay(D(2026, 12, 24)).ShouldBeTrue();
        calendar.IsWorkingDay(D(2026, 12, 26)).ShouldBeFalse(); // a Saturday
        calendar.NextWorkingDay(D(2026, 12, 23)).ShouldBe(D(2026, 12, 24));
    }

    [Fact]
    public void Extra_holidays_are_days_off_too()
    {
        var calendar = new WorkingCalendar(new CalendarOptions { ExtraHolidays = [D(2026, 12, 31)] });
        calendar.IsWorkingDay(D(2026, 12, 31)).ShouldBeFalse();
        calendar.NextWorkingDay(D(2026, 12, 30)).ShouldBe(D(2027, 1, 1));
    }

    [Fact]
    public void Today_is_taken_in_the_calendars_time_zone()
    {
        var prague = new WorkingCalendar(new CalendarOptions { TimeZone = "Europe/Prague" });
        var lateUtc = new FixedTime(new DateTimeOffset(2026, 12, 4, 23, 30, 0, TimeSpan.Zero));
        prague.Today(lateUtc).ShouldBe(D(2026, 12, 5));
        WorkingCalendar.Default.Today(lateUtc).ShouldBe(D(2026, 12, 4));
    }

    [Fact]
    public void An_unknown_holiday_set_is_refused()
        => Should.Throw<ArgumentException>(() => new WorkingCalendar(new CalendarOptions { Holidays = "Atlantis" }));

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
