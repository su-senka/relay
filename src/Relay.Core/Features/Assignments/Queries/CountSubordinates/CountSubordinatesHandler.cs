using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Core.Features.Assignments.Queries.CountSubordinates;

public class CountSubordinatesHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<CountSubordinatesQuery, int>
{
    public async Task<int> Handle(CountSubordinatesQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.CountSubordinates(
            request.Id,
            await visibility.ForAssignmentAsync(request.Id, cancellationToken));
}
