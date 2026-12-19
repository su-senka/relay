namespace Relay.Core.Features.Sections.Contracts;

public record SectionResponse
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public int TotalAssignments { get; init; }

    public int TotalCompletedCount { get; init; }

    public int TotalLateCount { get; init; }
}
