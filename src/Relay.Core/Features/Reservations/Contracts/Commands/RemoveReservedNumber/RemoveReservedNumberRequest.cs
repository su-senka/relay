namespace Relay.Core.Features.Reservations.Contracts.Commands.RemoveReservedNumber;

public record RemoveReservedNumberRequest
{
    public required Guid Guid { get; init; }
}
