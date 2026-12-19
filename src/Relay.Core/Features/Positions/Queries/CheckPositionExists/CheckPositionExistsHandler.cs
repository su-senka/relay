using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Positions.Queries.CheckPositionExists;

public class CheckPositionExistsHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckPositionExistsQuery, bool>
{
    public async Task<bool> Handle(CheckPositionExistsQuery request, CancellationToken cancellationToken)
    {
        return await unitOfWork.PositionsRepository.AbbreviationExistsAsync(request.Abbreviation, request.DepartmentId);
    }
}
