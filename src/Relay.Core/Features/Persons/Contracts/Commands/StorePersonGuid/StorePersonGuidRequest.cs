namespace Relay.Core.Features.Persons.Contracts.Commands.StorePersonGuid;

public record StorePersonGuidRequest
{
    public string Guid { get; init; } = string.Empty;
}
