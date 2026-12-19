using Shouldly;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Persons.Overview;

namespace Relay.Unit.Persons;

public sealed class PersonWorkStatsTests
{
    private static readonly DateTime Now = new(2026, 10, 20, 12, 0, 0);
    private static readonly DateTime Start = new(2025, 11, 1);
    private static readonly Guid Me = Guid.NewGuid();

    private static PersonWorkRow Row(State state, DateTime expected, DateTime? closed = null, DateTime? started = null, Guid? who = null)
        => new(who ?? Me, state, started ?? expected.AddDays(-10), expected, closed);

    private static PersonWorkStats Compute(params PersonWorkRow[] rows) => PersonWorkStats.Compute(rows, Now, Start, Now);

    [Fact]
    public void Load_SplitsIntoTheDisjointStates_PlusDueSoon()
    {
        var stats = Compute(
            Row(State.Ongoing, Now.AddDays(-1)),
            Row(State.Ongoing, Now.AddDays(3)),
            Row(State.Ongoing, Now.AddDays(30)),
            Row(State.InReview, Now.AddDays(-5)));

        // Ongoing is ongoing before its deadline: neither the overdue one nor the one in review.
        stats.Ongoing.ShouldBe(2);
        stats.Overdue.ShouldBe(1);
        stats.InReview.ShouldBe(1);
        stats.DueSoon.ShouldBe(1);
    }

    [Fact]
    public void Ongoing_EndsAtTheDeadline()
    {
        var stats = Compute(Row(State.Ongoing, Now), Row(State.Ongoing, Now.AddMinutes(1)));

        (stats.Ongoing, stats.Overdue).ShouldBe((1, 1));
    }

    [Fact]
    public void OnTimeRate_ComparesDates_AndIgnoresClosedBeforeTheWindow()
    {
        var stats = Compute(
            Row(State.Completed, new DateTime(2026, 9, 10), closed: new DateTime(2026, 9, 10, 17, 0, 0)),
            Row(State.Completed, new DateTime(2026, 9, 10), closed: new DateTime(2026, 9, 12)),
            Row(State.Completed, new DateTime(2024, 1, 10), closed: new DateTime(2024, 1, 20)));

        stats.Closed.ShouldBe(2);
        stats.OnTimeRate.ShouldBe(0.5);
    }

    [Fact]
    public void EmptyWindow_GivesTheLoadOnly_WithoutASeries()
    {
        var stats = PersonWorkStats.Compute(
            [Row(State.Ongoing, Now.AddDays(-1)), Row(State.Completed, Now, closed: new DateTime(2026, 9, 5))],
            Now, PersonWorkStats.NoWindowStart, PersonWorkStats.NoWindowEnd);

        (stats.Ongoing, stats.Overdue, stats.Closed).ShouldBe((0, 1, 0));
        stats.CompletedPerMonth.ShouldBeEmpty();
    }

    [Fact]
    public void NothingClosed_HasNoRates()
    {
        var stats = Compute(Row(State.Ongoing, Now.AddDays(5)));

        stats.OnTimeRate.ShouldBeNull();
        stats.MedianDaysToClose.ShouldBeNull();
    }

    [Fact]
    public void MedianDaysToClose_UsesStartToClose()
    {
        var stats = Compute(
            Row(State.Completed, Now, closed: new DateTime(2026, 9, 11), started: new DateTime(2026, 9, 1)),
            Row(State.Completed, Now, closed: new DateTime(2026, 9, 21), started: new DateTime(2026, 9, 1)),
            Row(State.Completed, Now, closed: new DateTime(2026, 9, 31 - 1), started: new DateTime(2026, 9, 1)));

        stats.MedianDaysToClose.ShouldBe(20);
    }

    [Fact]
    public void CompletedPerMonth_CoversEveryMonthOfTheWindow()
    {
        var stats = Compute(Row(State.Completed, Now, closed: new DateTime(2026, 9, 5)));

        stats.CompletedPerMonth.Count.ShouldBe(12);
        stats.CompletedPerMonth.First().ShouldBe(new MonthCount(2025, 11, 0));
        stats.CompletedPerMonth.Single(m => m is { Year: 2026, Month: 9 }).Count.ShouldBe(1);
    }

    [Fact]
    public void Comparison_IsHidden_ForSmallDepartments()
    {
        var rows = Enumerable.Range(0, DepartmentComparison.MinPeople - 1)
            .Select(_ => Row(State.Ongoing, Now.AddDays(3), who: Guid.NewGuid()))
            .ToList();

        DepartmentComparison.Build(rows, Now, Start, Now).ShouldBeNull();
    }

    [Fact]
    public void Comparison_GivesMedianAndRange_NotARank()
    {
        var rows = new List<PersonWorkRow>();
        for (var i = 1; i <= 5; i++)
            for (var j = 0; j < i; j++)
                rows.Add(Row(State.Ongoing, Now.AddDays(3), who: Guid.Parse($"00000000-0000-0000-0000-00000000000{i}")));

        var comparison = DepartmentComparison.Build(rows, Now, Start, Now)!;

        comparison.People.ShouldBe(5);
        comparison.Ongoing.ShouldBe(new Spread(3, 1, 5));
        comparison.OnTimeRate.ShouldBeNull();
    }
}
