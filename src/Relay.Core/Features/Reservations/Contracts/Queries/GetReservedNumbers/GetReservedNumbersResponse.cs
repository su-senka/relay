namespace Relay.Core.Features.Reservations.Contracts.Queries.GetReservedNumbers;

public record GetReservedNumbersResponse
{
    public required IReadOnlyList<ReservationResponse> Reservations { get; init; }
}
