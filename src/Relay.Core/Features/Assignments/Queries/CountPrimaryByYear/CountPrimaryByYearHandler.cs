using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Core.Features.Assignments.Queries.CountPrimaryByYear;

public class CountPrimaryByYearHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<CountPrimaryByYearQuery, int>
{
    public async Task<int> Handle(CountPrimaryByYearQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.CountPrimaryByYearAsync(
            request.Year,
            request.DepartmentId,
            await visibility.ForDepartmentAsync(request.DepartmentId, cancellationToken));
}
