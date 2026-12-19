using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentBase;

public class GetAssignmentBaseHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetAssignmentBaseQuery, AssignmentBaseData>
{
    public async Task<AssignmentBaseData> Handle(
        GetAssignmentBaseQuery request,
        CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);
        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(request.Id);
        var isPinned = await unitOfWork.AssignmentRepository.IsPinnedByAsync(request.UserId, request.Id);

        var adCache = await AssignmentBaseDataMap.FetchAdUsersAsync(
            directory, AssignmentBaseDataMap.CollectAdGuids(assignment));

        return AssignmentBaseDataMap.Map(assignment, adCache, isPinned);
    }
}
