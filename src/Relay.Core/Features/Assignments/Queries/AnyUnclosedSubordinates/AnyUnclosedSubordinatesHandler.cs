using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.AnyUnclosedSubordinates;

public class AnyUnclosedSubordinatesHandler(IUnitOfWork unitOfWork) : IRequestHandler<AnyUnclosedSubordinatesQuery, bool>
{
    public async Task<bool> Handle(AnyUnclosedSubordinatesQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.AnyUnclosedSubsAsync(request.Id);
}
