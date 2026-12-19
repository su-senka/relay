namespace Relay.Core.Features.Sections.Contracts.Commands.UpdateSection;

public record UpdateSectionRequest
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;
}
