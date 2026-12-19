using Relay.Core.Common.Messaging;
using Relay.Core.Features.Reservations.Contracts;

namespace Relay.Core.Features.Reservations.Queries.GetCommonUnusedReservedNumbers;

public record GetCommonUnusedReservedNumbersQuery(int Year, int[] DepartmentIds) : IRequest<IReadOnlyList<ReservationResponse>>;
