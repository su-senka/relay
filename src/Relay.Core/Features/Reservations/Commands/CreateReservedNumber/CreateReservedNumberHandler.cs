using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Reservations.Models;
using Relay.Core.Features.Reservations.Contracts.Commands.CreateReservedNumber;

namespace Relay.Core.Features.Reservations.Commands.CreateReservedNumber;

public class CreateReservedNumberHandler(IUnitOfWork unitOfWork) : IRequestHandler<CreateReservedNumberCommand, CreateReservedNumberResponse>
{
    public async Task<CreateReservedNumberResponse> Handle(CreateReservedNumberCommand request, CancellationToken cancellationToken)
    {
        var bo = new CreateReservedNumberBo
        {
            Number = request.Number,
            DepartmentId = request.DepartmentId,
            AssignmentId = request.AssignmentId,
            OwnerId = request.OwnerId,
            Note = request.Note,
            Year = request.Year
        };

        await unitOfWork.PeopleRepository.TryCreateAsync(bo.OwnerId);
        var dataModel = MapCreateReservedNumberBoToReservedNumber(bo);
        await unitOfWork.ReservationsRepository.AddReservedNumberAsync(dataModel);

        return new CreateReservedNumberResponse();
    }

    public ReservedNumber MapCreateReservedNumberBoToReservedNumber(CreateReservedNumberBo data)
        => new() { DepartmentId = data.DepartmentId, Number = data.Number, Year = data.Year, OwnerId = new Guid(data.OwnerId), Note = data.Note, };
}
