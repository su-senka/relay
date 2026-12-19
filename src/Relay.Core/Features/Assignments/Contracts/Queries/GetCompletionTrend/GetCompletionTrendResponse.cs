namespace Relay.Core.Features.Assignments.Contracts.Queries.GetCompletionTrend;

public sealed class GetCompletionTrendResponse
{
    public required IReadOnlyList<CompletionTrendMonth> Months { get; init; }
}

/// <summary>One month of the dashboard trend: tasks completed and tasks created in it.</summary>
public sealed record CompletionTrendMonth(int Month, int Completed, int Created);
