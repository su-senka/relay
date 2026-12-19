using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.GetPrimaryByYear;

public class GetPrimaryByYearHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetPrimaryByYearQuery, IEnumerable<AssignmentBaseData>>
{
    public async Task<IEnumerable<AssignmentBaseData>> Handle(
        GetPrimaryByYearQuery request,
        CancellationToken cancellationToken)
    {
        var context = await visibility.ForDepartmentAsync(request.DepartmentId, cancellationToken);
        var assignments = await unitOfWork.AssignmentRepository.GetPrimaryByYearAsync(
            request.Year, request.DepartmentId, context);

        var adCache = await AssignmentBaseDataMap.FetchAdUsersAsync(
            directory, assignments.SelectMany(AssignmentBaseDataMap.CollectAdGuids));

        return assignments.Select(a => AssignmentBaseDataMap.Map(a, adCache));
    }
}
