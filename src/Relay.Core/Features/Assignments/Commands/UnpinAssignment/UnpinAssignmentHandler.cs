using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Assignments.Commands.UnpinAssignment;

public class UnpinAssignmentHandler(IUnitOfWork unitOfWork) : IRequestHandler<UnpinAssignmentCommand>
{
    public async Task Handle(UnpinAssignmentCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.PeopleRepository.GetByGuidIncludePinnedAsync(new Guid(request.UserId));
        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(request.AssignmentId);
        user.PinnedAssignments.Remove(assignment);

        await unitOfWork.SaveChangesAsync();
    }
}
