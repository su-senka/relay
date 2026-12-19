namespace Relay.Core.Features.Reservations.Contracts.Queries.GetCommonUnusedReservedNumbers;

public record GetCommonUnusedReservedNumbersResponse
{
    public required IReadOnlyList<ReservationResponse> Reservations { get; init; }
}
