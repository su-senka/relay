namespace Relay.Core.Common.Calendar;

public static class HolidaySets
{
    public const string None = "None";
    public const string Czech = "Czech";

    public static IReadOnlyList<string> Names { get; } = [None, Czech];

    public static bool IsKnown(string? name) => Names.Contains(name, StringComparer.OrdinalIgnoreCase);

    public static Func<int, IEnumerable<DateOnly>> For(string name)
        => string.Equals(name, Czech, StringComparison.OrdinalIgnoreCase) ? CzechHolidays
            : string.Equals(name, None, StringComparison.OrdinalIgnoreCase) ? _ => []
            : throw new ArgumentException($"Unknown holiday set '{name}'. Use one of: {string.Join(", ", Names)}.", nameof(name));

    private static readonly (int Month, int Day)[] CzechFixed =
    [
        (1, 1), (5, 1), (5, 8), (7, 5), (7, 6), (9, 28), (10, 28), (11, 17), (12, 24), (12, 25), (12, 26),
    ];

    // Czech public holidays: the fixed ones plus Good Friday and Easter Monday.
    public static IEnumerable<DateOnly> CzechHolidays(int year)
    {
        var easter = EasterSunday(year);
        return [.. CzechFixed.Select(f => new DateOnly(year, f.Month, f.Day)), easter.AddDays(-2), easter.AddDays(1)];
    }

    // Easter Sunday, the anonymous Gregorian algorithm (Meeus/Jones/Butcher).
    public static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31;
        var day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }
}
