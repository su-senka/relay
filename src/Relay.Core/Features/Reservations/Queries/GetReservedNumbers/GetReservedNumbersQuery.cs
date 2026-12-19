using Relay.Core.Common.Messaging;
using Relay.Core.Features.Reservations.Contracts;

namespace Relay.Core.Features.Reservations.Queries.GetReservedNumbers;

public record GetReservedNumbersQuery(int DepartmentId, int Year) : IRequest<IReadOnlyList<ReservationResponse>>;
