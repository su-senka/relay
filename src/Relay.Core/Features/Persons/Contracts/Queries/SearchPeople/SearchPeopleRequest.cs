namespace Relay.Core.Features.Persons.Contracts.Queries.SearchPeople;

public record SearchPeopleRequest
{
    public string SearchString { get; init; } = string.Empty;

    public int MaxResults { get; init; } = 10;

    public int PrimaryLocality { get; init; } = 0;
}
