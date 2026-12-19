using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.SearchPrimaryByCode;

public class SearchPrimaryByCodeHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<SearchPrimaryByCodeQuery, IEnumerable<AssignmentBaseData>>
{
    public async Task<IEnumerable<AssignmentBaseData>> Handle(
        SearchPrimaryByCodeQuery request,
        CancellationToken cancellationToken)
    {
        var context = await visibility.ForCallerAsync(cancellationToken);
        var assignments = await unitOfWork.AssignmentRepository.SearchPrimaryByCode(
            request.SearchString, request.Amount, context);

        var adCache = await AssignmentBaseDataMap.FetchAdUsersAsync(
            directory, assignments.SelectMany(AssignmentBaseDataMap.CollectAdGuids));

        return assignments.Select(a => AssignmentBaseDataMap.Map(a, adCache));
    }
}
