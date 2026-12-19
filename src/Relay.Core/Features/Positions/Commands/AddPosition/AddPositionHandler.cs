using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Positions.Models;

namespace Relay.Core.Features.Positions.Commands.AddPosition;

public class AddPositionHandler(IUnitOfWork unitOfWork) : IRequestHandler<AddPositionCommand, Nothing>
{
    public async Task<Nothing> Handle(AddPositionCommand request, CancellationToken cancellationToken)
    {
        var requestBo = new AddPositionRequestBo
        {
            Abbreviation = request.Abbreviation,
            PositionName = request.PositionName,
            ManagerGuid = request.ManagerGuid,
            DepartmentId = request.DepartmentId
        };

        await unitOfWork.PeopleRepository.TryCreateAsync(requestBo.ManagerGuid);

        var newFunctionDb = MapPositionBoToPosition(requestBo);

        await unitOfWork.PositionsRepository.AddAsync(newFunctionDb);

        return Nothing.Value;
    }

    public Position MapPositionBoToPosition(AddPositionRequestBo requestBo)
    {
        var newPosition = new Position
        {
            Abbreviation = requestBo.Abbreviation,
            PositionName = requestBo.PositionName,
            DepartmentId = requestBo.DepartmentId
        };

        if (string.IsNullOrEmpty(requestBo.ManagerGuid))
            throw new Exception($"Could not map managerfunctionbo to managerfunction, manager is null");
        newPosition.ManagerGuid = new Guid(requestBo.ManagerGuid);

        return newPosition;
    }
}
