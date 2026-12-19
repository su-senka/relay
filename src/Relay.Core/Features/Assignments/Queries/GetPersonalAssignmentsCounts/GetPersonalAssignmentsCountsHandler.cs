using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetPersonalAssignmentsCounts;

public class GetPersonalAssignmentsCountsHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<GetPersonalAssignmentsCountsQuery, GetPersonalAssignmentsCountsResponse>
{
    public async Task<GetPersonalAssignmentsCountsResponse> Handle(
        GetPersonalAssignmentsCountsQuery request,
        CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.GetPersonalAssignmentsCountsAsync(request.PersonGuid, request.Year);
}
