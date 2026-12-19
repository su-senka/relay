using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.GetDeleteImpact;

public class GetDeleteImpactHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetDeleteImpactQuery, GetDeleteImpactResponse>
{
    public async Task<GetDeleteImpactResponse> Handle(GetDeleteImpactQuery request, CancellationToken cancellationToken)
        => new(await unitOfWork.AssignmentRepository.CountLiveDescendantsAsync(request.Ids, cancellationToken));
}
