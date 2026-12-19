using Relay.Core.Common.Messaging;
using Relay.Core.Features.Reservations.Contracts.Commands.CreateReservedNumber;

namespace Relay.Core.Features.Reservations.Commands.CreateReservedNumber;

public record CreateReservedNumberCommand(
    short Number,
    int DepartmentId,
    int? AssignmentId,
    string OwnerId,
    string Note,
    int Year
) : IRequest<CreateReservedNumberResponse>;
