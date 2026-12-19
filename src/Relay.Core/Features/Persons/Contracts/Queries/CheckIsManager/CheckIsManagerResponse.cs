namespace Relay.Core.Features.Persons.Contracts.Queries.CheckIsManager;

public record CheckIsManagerResponse
{
    public bool IsManager { get; init; }
}
