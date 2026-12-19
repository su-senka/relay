using Relay.Core.Common.Messaging;
using System;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Reservations.Commands.RemoveReservedNumber;

public class RemoveReservedNumberHandler(IUnitOfWork unitOfWork) : IRequestHandler<RemoveReservedNumberCommand>
{
    public async Task Handle(RemoveReservedNumberCommand request, CancellationToken cancellationToken)
    {
        await unitOfWork.ReservationsRepository.RemoveReservedNumberAsync(request.Guid);
    }
}
