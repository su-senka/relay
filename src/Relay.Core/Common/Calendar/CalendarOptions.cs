namespace Relay.Core.Common.Calendar;

// When reminders go out and which days count as working days. Default: Monday to Friday, no
// holidays, 06:00 UTC.
public sealed class CalendarOptions
{
    public const string SectionName = "Calendar";

    // An IANA or Windows time zone id. "Today" and the reminder time are taken in it.
    public string TimeZone { get; set; } = "UTC";

    public TimeOnly ReminderTime { get; set; } = new(6, 0);

    // A built-in holiday set: "None" or "Czech" (see HolidaySets).
    public string Holidays { get; set; } = HolidaySets.None;

    // Days off on top of the set, such as a company shutdown.
    public List<DateOnly> ExtraHolidays { get; set; } = [];
}
