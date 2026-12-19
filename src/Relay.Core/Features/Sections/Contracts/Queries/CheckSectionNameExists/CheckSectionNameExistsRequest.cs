namespace Relay.Core.Features.Sections.Contracts.Queries.CheckSectionNameExists;

public record CheckSectionNameExistsRequest
{
    public string Name { get; init; } = string.Empty;

    public int DepartmentId { get; init; }
}
