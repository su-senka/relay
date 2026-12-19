using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Departments.Queries.CheckIsAnyDepartmentAdmin;

public class CheckIsAnyDepartmentAdminHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckIsAnyDepartmentAdminQuery, bool>
{
    public async Task<bool> Handle(CheckIsAnyDepartmentAdminQuery request, CancellationToken cancellationToken)
    {
        if (request.IsSuperAdmin)
            return true;

        var userGuid = new Guid(request.Guid);

        var allDepartments = await unitOfWork.DepartmentRepository.GetAllAsync();

        var isAdmin = allDepartments.SelectMany(x => x.Admins).Select(x => x.GUID).Contains(userGuid);

        return isAdmin;
    }
}
