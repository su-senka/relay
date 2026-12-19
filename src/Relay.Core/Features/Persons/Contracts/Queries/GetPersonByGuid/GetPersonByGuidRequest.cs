namespace Relay.Core.Features.Persons.Contracts.Queries.GetPersonByGuid;

public record GetPersonByGuidRequest
{
    public string Guid { get; init; } = string.Empty;
}
