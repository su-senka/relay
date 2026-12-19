using Relay.Core.Common.Messaging;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;

namespace Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;

public class ChangeAssignmentSharingHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext)
    : IRequestHandler<ChangeAssignmentSharingCommand, ChangeAssignmentSharingResponse>
{
    public async Task<ChangeAssignmentSharingResponse> Handle(ChangeAssignmentSharingCommand request, CancellationToken cancellationToken)
    {
        var model = request.Request;
        var actor = currentUser.GetActor(new Guid(request.UserGuid));

        await using var tx = await unitOfWork.BeginTransactionAsync(cancellationToken);

        auditContext.Actor = actor;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(model.AssignmentId);
        unitOfWork.AssignmentRepository.SetOriginalRowVersion(assignment, model.RowVersion);

        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(model.DepartmentId);

        switch (model.Action)
        {
            case SharingAction.Share:
                assignment.Share(department.Id, department.DepartmentName);
                break;
            case SharingAction.Unshare:
                assignment.Unshare(department.Id, department.DepartmentName);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(request), model.Action, "Unknown sharing action.");
        }

        try
        {
            await unitOfWork.AssignmentRepository.SaveChangesAsync();
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new AssignmentConcurrencyException(assignment.Id, ex);
        }

        return new ChangeAssignmentSharingResponse
        {
            DepartmentIds = assignment.AssignmentDepartments.Select(u => u.DepartmentId).ToList(),
        };
    }
}
