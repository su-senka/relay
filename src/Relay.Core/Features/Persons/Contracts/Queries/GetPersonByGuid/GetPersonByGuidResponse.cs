namespace Relay.Core.Features.Persons.Contracts.Queries.GetPersonByGuid;

public record GetPersonByGuidResponse
{
    public PersonResponse? Person { get; init; }
}
