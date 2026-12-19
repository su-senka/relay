using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Queries.CheckPrimaryNumberTaken;

public class CheckPrimaryNumberTakenHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckPrimaryNumberTakenQuery, bool>
{
    public async Task<bool> Handle(CheckPrimaryNumberTakenQuery request, CancellationToken cancellationToken)
        => await unitOfWork.AssignmentRepository.PrimaryExistsByNumber(request.Number, request.DepartmentId, request.Year);
}
