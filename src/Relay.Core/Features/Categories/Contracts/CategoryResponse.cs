namespace Relay.Core.Features.Categories.Contracts;

public record CategoryResponse
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required int DepartmentId { get; init; }

    public int TotalAssignments { get; init; }
}
