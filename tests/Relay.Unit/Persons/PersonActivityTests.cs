using Shouldly;
using Relay.Core.Features.Persons.Overview;

namespace Relay.Unit.Persons;

public sealed class PersonActivityTests
{
    private static readonly TimeZoneInfo Prague = TimeZoneInfo.FindSystemTimeZoneById("Europe/Prague");

    [Fact]
    public void Build_CountsSavesAndCommentsPerLocalDay_AndLeavesEmptyDaysOut()
    {
        var stamps = new PersonActivityStamps(
            SavesUtc:
            [
                new DateTime(2026, 3, 2, 9, 0, 0),
                new DateTime(2026, 3, 2, 15, 30, 0),
                new DateTime(2026, 3, 5, 8, 0, 0),
            ],
            CommentsLocal: [new DateTime(2026, 3, 2, 11, 0, 0), new DateTime(2026, 3, 9, 11, 0, 0)]);

        var activity = PersonActivity.Build(2026, stamps, Prague);

        activity.Year.ShouldBe(2026);
        activity.Days.ShouldBe(
        [
            new ActivityDay(new DateOnly(2026, 3, 2), 2, 1),
            new ActivityDay(new DateOnly(2026, 3, 5), 1, 0),
            new ActivityDay(new DateOnly(2026, 3, 9), 0, 1),
        ]);
    }

    [Fact]
    public void Build_PutsALateEveningSaveOnItsLocalDay_NotTheUtcOne()
    {
        // 23:30 UTC on 31 Dec is already 1 Jan in Prague: next year's calendar, not this one.
        var stamps = new PersonActivityStamps([new DateTime(2025, 12, 31, 23, 30, 0), new DateTime(2026, 6, 30, 22, 30, 0)], []);

        var activity = PersonActivity.Build(2026, stamps, Prague);

        activity.Days.ShouldBe(
        [
            new ActivityDay(new DateOnly(2026, 1, 1), 1, 0),
            new ActivityDay(new DateOnly(2026, 7, 1), 1, 0),
        ]);
    }

    [Fact]
    public void Window_IsTheLocalYear_InUtc()
    {
        var (from, to) = PersonActivity.Window(2026, Prague);

        from.ShouldBe(new DateTime(2025, 12, 31, 23, 0, 0));
        to.ShouldBe(new DateTime(2026, 12, 31, 23, 0, 0));
    }
}
