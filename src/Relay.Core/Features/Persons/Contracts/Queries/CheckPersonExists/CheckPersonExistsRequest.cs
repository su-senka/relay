namespace Relay.Core.Features.Persons.Contracts.Queries.CheckPersonExists;

public record CheckPersonExistsRequest
{
    public string Guid { get; init; } = string.Empty;
}
