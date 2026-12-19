using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Core.Features.Assignments.Queries.AnySubordinates;

public class AnySubordinatesHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<AnySubordinatesQuery, bool>
{
    public async Task<bool> Handle(AnySubordinatesQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.AnySubordinatesAsync(
            request.Id,
            await visibility.ForAssignmentAsync(request.Id, cancellationToken));
}
