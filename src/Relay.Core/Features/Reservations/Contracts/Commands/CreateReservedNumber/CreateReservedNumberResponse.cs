namespace Relay.Core.Features.Reservations.Contracts.Commands.CreateReservedNumber;

public record CreateReservedNumberResponse
{
    public string Message { get; init; } = "Reserved number created successfully";
}
