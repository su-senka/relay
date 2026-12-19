using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetPersonalAssignmentsCounts;

public class CountPersonalAssignmentsHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<CountPersonalAssignmentsQuery, GetPersonalAssignmentsCountsResponse>
{
    public async Task<GetPersonalAssignmentsCountsResponse> Handle(
        CountPersonalAssignmentsQuery request,
        CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.GetPersonalAssignmentsCountsAsync(
            ListPersonalAssignmentsHandler.ToPersonalAssignmentsFilter(request.Request),
            await visibility.ForCallerAsync(cancellationToken));
}
