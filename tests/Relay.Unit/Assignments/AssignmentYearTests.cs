using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Domain;

namespace Relay.Unit.Assignments;

/// <summary>A task shows in every year it runs in.</summary>
public sealed class AssignmentYearTests
{
    private static readonly DateTime Now = new(2026, 11, 26);

    private static Assignment Task(int year, DateTime started, DateTime due)
        => Assignment.Create(Guid.NewGuid(), "Task", "", year, 0, null, null, started, due, 0, DateTime.UtcNow);

    private static bool Shows(Assignment a, int year) => AssignmentYear.RunsIn(year, Now).Compile()(a);

    [Fact]
    public void A_task_shows_in_its_own_year_even_when_closed_or_transferred()
    {
        var done = Task(2026, new(2026, 1, 5), new(2026, 3, 1));
        done.ChangeState(State.Completed, new(2026, 2, 1));
        Shows(done, 2026).ShouldBeTrue();

        var moved = Task(2026, new(2026, 1, 5), new(2027, 3, 31));
        moved.MarkTransferred();
        Shows(moved, 2026).ShouldBeTrue();
    }

    [Fact]
    public void An_ongoing_task_runs_in_every_year_up_to_its_deadline()
    {
        var a = Task(2026, new(2026, 6, 1), new(2027, 3, 31));
        Shows(a, 2027).ShouldBeTrue();
        Shows(a, 2026).ShouldBeTrue();
        Shows(a, 2028).ShouldBeFalse();
    }

    [Fact]
    public void A_task_completed_in_its_year_does_not_show_in_the_next()
    {
        var a = Task(2026, new(2026, 6, 1), new(2027, 3, 31));
        a.ChangeState(State.Completed, new(2026, 11, 10));
        Shows(a, 2027).ShouldBeFalse();
        Shows(a, 2026).ShouldBeTrue();
    }

    [Fact]
    public void An_overdue_open_task_runs_until_today()
    {
        var a = Task(2025, new(2025, 2, 1), new(2025, 6, 30));
        Shows(a, 2025).ShouldBeTrue();
        Shows(a, 2026).ShouldBeTrue();
        Shows(a, 2027).ShouldBeFalse();
    }

    [Fact]
    public void A_transferred_original_stays_out_of_other_years()
    {
        var a = Task(2026, new(2026, 6, 1), new(2027, 3, 31));
        a.MarkTransferred();
        Shows(a, 2027).ShouldBeFalse();
        Shows(a, 2026).ShouldBeTrue();
    }

    [Fact]
    public void A_canceled_task_without_a_close_date_falls_back_to_its_deadline()
    {
        var a = Task(2026, new(2026, 6, 1), new(2027, 3, 31));
        a.ChangeState(State.Canceled, null);
        Shows(a, 2027).ShouldBeTrue();
        Shows(a, 2028).ShouldBeFalse();
    }

    [Fact]
    public void A_task_in_review_counts_as_open()
    {
        var a = Task(2025, new(2025, 2, 1), new(2025, 6, 30));
        a.SubmitForReview();
        Shows(a, 2026).ShouldBeTrue();
        Shows(a, 2027).ShouldBeFalse();
    }
}
