namespace Relay.Core.Features.Persons.Contracts.Queries.GetDeputy;

public record GetDeputyResponse
{
    public PersonResponse? Deputy { get; init; }
}
