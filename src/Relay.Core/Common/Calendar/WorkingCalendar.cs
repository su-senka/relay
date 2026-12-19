using System.Collections.Concurrent;

namespace Relay.Core.Common.Calendar;

public interface IWorkingCalendar
{
    TimeZoneInfo TimeZone { get; }

    DateOnly Today(TimeProvider time);

    bool IsHoliday(DateOnly d);

    bool IsWorkingDay(DateOnly d);

    // The first working day after d.
    DateOnly NextWorkingDay(DateOnly d);

    // The last working day before d.
    DateOnly PreviousWorkingDay(DateOnly d);

    // d for 0; otherwise NextWorkingDay n times.
    DateOnly AddWorkingDays(DateOnly d, int n);
}

// Monday to Friday minus the configured holidays. The per-year holiday sets are cached.
public sealed class WorkingCalendar : IWorkingCalendar
{
    private readonly Func<int, IEnumerable<DateOnly>> _holidaysOf;
    private readonly HashSet<DateOnly> _extra;
    private readonly ConcurrentDictionary<int, HashSet<DateOnly>> _byYear = new();

    public WorkingCalendar(CalendarOptions options)
    {
        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
        _holidaysOf = HolidaySets.For(options.Holidays);
        _extra = [.. options.ExtraHolidays];
    }

    public static WorkingCalendar Default { get; } = new(new CalendarOptions());

    public TimeZoneInfo TimeZone { get; }

    public DateOnly Today(TimeProvider time)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, TimeZone));

    public bool IsHoliday(DateOnly d)
        => _extra.Contains(d) || _byYear.GetOrAdd(d.Year, year => [.. _holidaysOf(year)]).Contains(d);

    public bool IsWorkingDay(DateOnly d)
        => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !IsHoliday(d);

    public DateOnly NextWorkingDay(DateOnly d)
    {
        do d = d.AddDays(1);
        while (!IsWorkingDay(d));
        return d;
    }

    public DateOnly PreviousWorkingDay(DateOnly d)
    {
        do d = d.AddDays(-1);
        while (!IsWorkingDay(d));
        return d;
    }

    public DateOnly AddWorkingDays(DateOnly d, int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        for (var i = 0; i < n; i++)
            d = NextWorkingDay(d);
        return d;
    }
}
