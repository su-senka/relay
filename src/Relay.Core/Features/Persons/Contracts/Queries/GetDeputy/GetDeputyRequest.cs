namespace Relay.Core.Features.Persons.Contracts.Queries.GetDeputy;

public record GetDeputyRequest
{
    public Guid UserGuid { get; init; }
}
