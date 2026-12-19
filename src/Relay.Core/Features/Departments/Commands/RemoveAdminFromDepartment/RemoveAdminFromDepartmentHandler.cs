using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Departments.Commands.RemoveAdminFromDepartment;

public class RemoveAdminFromDepartmentHandler(IUnitOfWork unitOfWork) : IRequestHandler<RemoveAdminFromDepartmentCommand, Nothing>
{
    public async Task<Nothing> Handle(RemoveAdminFromDepartmentCommand request, CancellationToken cancellationToken)
    {
        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(request.DepartmentId);
        var adminGuid = new Guid(request.AdminGuid);

        var adminToRemove = department.Admins.Find(x => x.GUID == adminGuid)
            ?? throw new ArgumentNullException(nameof(adminGuid));

        department.Admins.Remove(adminToRemove);

        await unitOfWork.DepartmentRepository.UpdateAsync(department);

        return Nothing.Value;
    }
}
