namespace Relay.Core.Features.Persons.Overview;

/// <summary>
/// When a person did something, raw: one time per save of theirs on a task (however many fields
/// the save changed), and one per comment. Saves are UTC (the change log); comments are the
/// server's local time, as they are stored (CommentsMapper: DateTime.Now).
/// </summary>
public sealed record PersonActivityStamps(IReadOnlyList<DateTime> SavesUtc, IReadOnlyList<DateTime> CommentsLocal);

/// <summary>One day of the calendar: the person's saves and comments that day.</summary>
public sealed record ActivityDay(DateOnly Date, int Changes, int Comments);

/// <summary>
/// A person's activity per day of one calendar year, for the calendar on My work and the person
/// page: edits, state changes, uploads and the like (each save once) plus comments. Days are the
/// server's local days; days with nothing are left out.
/// </summary>
public sealed record PersonActivity(int Year, IReadOnlyList<ActivityDay> Days)
{
    /// <summary>The year's first and last local moment, in UTC, for the change-log query.</summary>
    public static (DateTime FromUtc, DateTime ToUtc) Window(int year, TimeZoneInfo zone)
        => (TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, 1, 1), zone),
            TimeZoneInfo.ConvertTimeToUtc(new DateTime(year + 1, 1, 1), zone));

    public static PersonActivity Build(int year, PersonActivityStamps stamps, TimeZoneInfo zone)
    {
        var changes = stamps.SavesUtc
            .Select(t => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(t, DateTimeKind.Utc), zone)))
            .Where(d => d.Year == year)
            .CountBy(d => d)
            .ToDictionary();
        var comments = stamps.CommentsLocal
            .Select(DateOnly.FromDateTime)
            .Where(d => d.Year == year)
            .CountBy(d => d)
            .ToDictionary();

        var days = changes.Keys.Union(comments.Keys)
            .Order()
            .Select(d => new ActivityDay(d, changes.GetValueOrDefault(d), comments.GetValueOrDefault(d)))
            .ToList();
        return new PersonActivity(year, days);
    }
}
