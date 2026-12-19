using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Commands.PinAssignment;

public class PinAssignmentHandler(IUnitOfWork unitOfWork) : IRequestHandler<PinAssignmentCommand, PinResult>
{
    public async Task<PinResult> Handle(PinAssignmentCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.AssignmentRepository.IsPinnedByAsync(request.UserId, request.AssignmentId))
            return PinResult.Conflict;

        var user = await unitOfWork.PeopleRepository.GetByGuidIncludePinnedAsync(new Guid(request.UserId));

        if (user.PinnedAssignments.Count >= 10)
            return PinResult.MaxedOut;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(request.AssignmentId);
        user.PinnedAssignments.Add(assignment);

        await unitOfWork.SaveChangesAsync();
        return PinResult.Success;
    }
}
