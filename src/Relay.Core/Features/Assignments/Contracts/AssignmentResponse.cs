namespace Relay.Core.Features.Assignments.Contracts;

public record AssignmentResponse
{
    public required int Id { get; init; }

    public int? ParentId { get; init; }

    public required int Level { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }

    public string Description { get; init; } = string.Empty;

    public required int State { get; init; }

    public required int Priority { get; init; }

    public string? ResponsibleGuid { get; init; }

    public required DateTime DateStarted { get; init; }

    public DateTime? DateOfExpectedCompletion { get; init; }

    public required int PercentFinished { get; init; }

    public int? CategoryId { get; init; }

    public required int Year { get; init; }

    public byte[] RowVersion { get; init; } = [];
}
