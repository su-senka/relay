using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.GetSharedAssignmentIds;

public class GetSharedAssignmentIdsHandler(IUnitOfWork unitOfWork) : IRequestHandler<GetSharedAssignmentIdsQuery, int[]>
{
    public async Task<int[]> Handle(GetSharedAssignmentIdsQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.GetSharedIds(request.DepartmentId);
}
