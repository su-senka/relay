namespace Relay.Core.Features.Sections.Contracts.Queries.CheckSectionNameExists;

public record CheckSectionNameExistsResponse
{
    public bool Exists { get; init; }
}
