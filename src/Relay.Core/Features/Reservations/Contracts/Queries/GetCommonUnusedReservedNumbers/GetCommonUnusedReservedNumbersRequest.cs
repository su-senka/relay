namespace Relay.Core.Features.Reservations.Contracts.Queries.GetCommonUnusedReservedNumbers;

public record GetCommonUnusedReservedNumbersRequest
{
    public required int Year { get; init; }

    public required int[] DepartmentIds { get; init; }
}
