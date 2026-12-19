using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Positions.Queries.CheckPositionHasAssignments;

public record CheckPositionHasAssignmentsQuery(int Id) : IRequest<bool>;

public class CheckPositionHasAssignmentsHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckPositionHasAssignmentsQuery, bool>
{
    public Task<bool> Handle(CheckPositionHasAssignmentsQuery request, CancellationToken cancellationToken)
        => unitOfWork.PositionsRepository.AnyAssignmentsAsync(request.Id);
}
