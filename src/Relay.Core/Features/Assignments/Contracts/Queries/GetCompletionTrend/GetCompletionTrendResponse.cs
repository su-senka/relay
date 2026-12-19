namespace Relay.Core.Features.Assignments.Contracts.Queries.GetCompletionTrend;

public sealed class GetCompletionTrendResponse
{
    public required IReadOnlyList<CompletionTrendMonth> Months { get; init; }
}

public sealed record CompletionTrendMonth(int Month, int Completed);
