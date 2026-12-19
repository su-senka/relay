using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Persons.Overview;

/// <summary>One assignment the person is responsible for: just the columns the statistics need.</summary>
public sealed record PersonWorkRow(
    Guid ResponsibleGuid,
    State State,
    DateTime DateStarted,
    DateTime DateOfExpectedCompletion,
    DateTime? DateClosed);

public sealed record MonthCount(int Year, int Month, int Count);

/// <summary>
/// A person's load and delivery, over the assignments they are responsible for. Only the
/// responsible person counts for rates: one accountable person per assignment, so the numbers
/// are unambiguous. Solvers, co-workers and informed people appear in lists, not here.
/// </summary>
public sealed record PersonWorkStats(
    int Ongoing,
    int Overdue,
    int DueSoon,
    int InReview,
    int Closed,
    double? OnTimeRate,
    double? MedianDaysToClose,
    IReadOnlyList<MonthCount> CompletedPerMonth)
{
    public const int DueSoonDays = 7;

    /// <summary>An empty delivery window, for callers that only want the current load.</summary>
    public static readonly DateTime NoWindowStart = DateTime.MaxValue;
    public static readonly DateTime NoWindowEnd = DateTime.MinValue;

    /// <summary>
    /// <paramref name="windowStart"/>..<paramref name="windowEnd"/> bounds what counts as delivered; the load is always "now".
    /// Ongoing, Overdue and In review are the app's disjoint states, the personal lists'
    /// rule: ongoing before its deadline, ongoing with the deadline reached, waiting for review.
    /// </summary>
    public static PersonWorkStats Compute(IReadOnlyCollection<PersonWorkRow> rows, DateTime now, DateTime windowStart, DateTime windowEnd)
    {
        var ongoing = rows.Where(r => r.State == State.Ongoing).ToList();
        var closed = rows
            .Where(r => r.State == State.Completed && r.DateClosed is not null && r.DateClosed >= windowStart && r.DateClosed <= windowEnd)
            .ToList();

        var onTime = closed.Count(r => r.DateClosed!.Value.Date <= r.DateOfExpectedCompletion.Date);
        var days = closed
            .Select(r => Math.Max(0, (r.DateClosed!.Value - r.DateStarted).TotalDays))
            .ToList();

        return new PersonWorkStats(
            Ongoing: ongoing.Count(r => r.DateOfExpectedCompletion > now),
            Overdue: ongoing.Count(r => r.DateOfExpectedCompletion <= now),
            DueSoon: ongoing.Count(r => r.DateOfExpectedCompletion > now
                                        && r.DateOfExpectedCompletion <= now.AddDays(DueSoonDays)),
            InReview: rows.Count(r => r.State == State.InReview),
            Closed: closed.Count,
            OnTimeRate: closed.Count == 0 ? null : (double)onTime / closed.Count,
            MedianDaysToClose: Median(days),
            CompletedPerMonth: MonthSeries(closed, windowStart, windowEnd));
    }

    public static double? Median(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0)
            return null;

        var sorted = values.Order().ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    private static List<MonthCount> MonthSeries(List<PersonWorkRow> closed, DateTime windowStart, DateTime windowEnd)
    {
        var counts = closed
            .GroupBy(r => (r.DateClosed!.Value.Year, r.DateClosed!.Value.Month))
            .ToDictionary(g => g.Key, g => g.Count());

        var series = new List<MonthCount>();
        for (var month = new DateTime(windowStart.Year, windowStart.Month, 1); month <= windowEnd; month = month.AddMonths(1))
            series.Add(new MonthCount(month.Year, month.Month, counts.GetValueOrDefault((month.Year, month.Month))));

        return series;
    }
}

public sealed record Spread(double Median, double Min, double Max)
{
    public static Spread? Of(IReadOnlyCollection<double> values)
        => values.Count == 0 ? null : new Spread(PersonWorkStats.Median(values)!.Value, values.Min(), values.Max());
}

/// <summary>
/// Where the person stands against the rest of the department: median and range, never a rank. Hidden
/// (null from <see cref="Build"/>) when too few people have data, so a small department cannot expose
/// one colleague's numbers.
/// </summary>
public sealed record DepartmentComparison(int People, Spread? Ongoing, Spread? Overdue, Spread? OnTimeRate, Spread? MedianDaysToClose)
{
    public const int MinPeople = 5;

    public static DepartmentComparison? Build(IReadOnlyCollection<PersonWorkRow> departmentRows, DateTime now, DateTime windowStart, DateTime windowEnd)
    {
        var perPerson = departmentRows
            .GroupBy(r => r.ResponsibleGuid)
            .Select(g => PersonWorkStats.Compute(g.ToList(), now, windowStart, windowEnd))
            .ToList();

        if (perPerson.Count < MinPeople)
            return null;

        return new DepartmentComparison(
            perPerson.Count,
            Spread.Of(perPerson.Select(s => (double)s.Ongoing).ToList()),
            Spread.Of(perPerson.Select(s => (double)s.Overdue).ToList()),
            Spread.Of(perPerson.Where(s => s.OnTimeRate is not null).Select(s => s.OnTimeRate!.Value).ToList()),
            Spread.Of(perPerson.Where(s => s.MedianDaysToClose is not null).Select(s => s.MedianDaysToClose!.Value).ToList()));
    }
}
