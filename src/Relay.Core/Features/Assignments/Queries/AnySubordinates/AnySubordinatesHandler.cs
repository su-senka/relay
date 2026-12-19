using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.AnySubordinates;

public class AnySubordinatesHandler(IUnitOfWork unitOfWork) : IRequestHandler<AnySubordinatesQuery, bool>
{
    public async Task<bool> Handle(AnySubordinatesQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.AnySubordinatesAsync(request.Id);
}
