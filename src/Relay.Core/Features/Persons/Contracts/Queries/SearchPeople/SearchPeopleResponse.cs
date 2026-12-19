namespace Relay.Core.Features.Persons.Contracts.Queries.SearchPeople;

public record SearchPeopleResponse
{
    public IReadOnlyList<PersonResponse> People { get; init; } = [];
}
