using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.CountPrimaryByYear;

public class CountPrimaryByYearHandler(IUnitOfWork unitOfWork) : IRequestHandler<CountPrimaryByYearQuery, int>
{
    public async Task<int> Handle(CountPrimaryByYearQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.CountPrimaryByYearAsync(request.Year, request.DepartmentId);
}
