using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.GetNextFreeNumber;

public class GetNextFreeNumberHandler(IUnitOfWork unitOfWork) : IRequestHandler<GetNextFreeNumberQuery, int>
{
    public async Task<int> Handle(GetNextFreeNumberQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.GetFirstUnusedPrimaryNumberAsync(request.Year, request.DepartmentId);
}
