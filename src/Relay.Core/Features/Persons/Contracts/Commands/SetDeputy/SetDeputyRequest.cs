using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.Persons.Contracts.Commands.SetDeputy;

public record SetDeputyRequest
{
    public Guid DelegatorGuid { get; init; }

    public PersonResponse? NewDeputy { get; init; }
}
