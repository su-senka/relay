using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Core.Features.MyWork;

/// <summary>
/// The caller opened the task's detail: My work's "Viewed".
/// Anyone who may open the task may note that they did; the handler checks that.
/// </summary>
public record RecordAssignmentViewCommand(int Id) : IRequest, ISelfAuthorizedCommand;

public sealed class RecordAssignmentViewHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<RecordAssignmentViewCommand>
{
    public async Task Handle(RecordAssignmentViewCommand request, CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);
        var context = await visibility.ForCallerAsync(cancellationToken);
        await unitOfWork.AssignmentRepository.RecordViewAsync(
            context.Viewer.UserGuid, request.Id, DateTime.UtcNow, cancellationToken);
    }
}
