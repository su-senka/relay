using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Departments.Queries.CheckIsDepartmentAdmin;

public class CheckIsDepartmentAdminHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckIsDepartmentAdminQuery, bool>
{
    public async Task<bool> Handle(CheckIsDepartmentAdminQuery request, CancellationToken cancellationToken)
    {
        if (request.IsSuperAdmin)
            return true;

        var userGuid = new Guid(request.Guid);

        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(request.DepartmentId)
            ?? throw new ArgumentNullException(nameof(request.DepartmentId));

        var isAdmin = department.Admins.Select(x => x.GUID).Contains(userGuid);

        return isAdmin;
    }
}
