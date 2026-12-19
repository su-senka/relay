using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Positions.Models;

namespace Relay.Core.Features.Positions.Commands.UpdatePosition;

public class UpdatePositionHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdatePositionCommand, Nothing>
{
    public async Task<Nothing> Handle(UpdatePositionCommand request, CancellationToken cancellationToken)
    {
        var bo = new UpdatePositionRequestBo
        {
            Id = request.Id,
            Abbreviation = request.Abbreviation,
            PositionName = request.PositionName,
            ManagerGuid = request.ManagerGuid
        };

        var functionDb = await unitOfWork.PositionsRepository.GetByIdWithIncludesAsync(bo.Id);
        var updated = await MapUpdatePositionBoToPosition(bo, functionDb);

        await unitOfWork.PositionsRepository.UpdateAsync(updated);

        return Nothing.Value;
    }

    public async Task<Position> MapUpdatePositionBoToPosition(UpdatePositionRequestBo source, Position destination)
    {
        await unitOfWork.PeopleRepository.TryCreateAsync(source.ManagerGuid);
        destination.ManagerGuid = new Guid(source.ManagerGuid);
        destination.Abbreviation = source.Abbreviation;
        destination.PositionName = source.PositionName;

        return destination;
    }
}
