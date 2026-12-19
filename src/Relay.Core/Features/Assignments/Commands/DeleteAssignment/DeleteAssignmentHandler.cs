using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Assignments.Commands.DeleteAssignment;

public class DeleteAssignmentHandler(
    IUnitOfWork unitOfWork,
    IAssignmentDomainService domainService,
    IAuditContext auditContext) : IRequestHandler<DeleteAssignmentCommand>
{
    public async Task Handle(DeleteAssignmentCommand request, CancellationToken cancellationToken)
    {
        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(request.Id);
        var deletedNodePath = assignment.HierarchyPath;

        if (assignment.ParentId is int parentId)
        {
            auditContext.Raise(new SubAssignmentCanceled(
                parentId, assignment.Code, assignment.Name));
        }

        await unitOfWork.AssignmentRepository.RemoveAsync(request.Id);
        await unitOfWork.SaveChangesAsync();

        await domainService.RecomputeAncestorProgressAsync(deletedNodePath);
    }
}
