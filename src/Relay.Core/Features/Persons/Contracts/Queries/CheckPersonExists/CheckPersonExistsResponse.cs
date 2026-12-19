namespace Relay.Core.Features.Persons.Contracts.Queries.CheckPersonExists;

public record CheckPersonExistsResponse
{
    public bool Exists { get; init; }
}
