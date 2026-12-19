using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.CountSubordinates;

public class CountSubordinatesHandler(IUnitOfWork unitOfWork) : IRequestHandler<CountSubordinatesQuery, int>
{
    public async Task<int> Handle(CountSubordinatesQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.CountSubordinates(request.Id);
}
