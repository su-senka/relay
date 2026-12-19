namespace Relay.Core.Features.Sections.Contracts.Commands.CreateSection;

public record CreateSectionRequest
{
    public string Name { get; init; } = string.Empty;

    public int DepartmentId { get; init; }
}
