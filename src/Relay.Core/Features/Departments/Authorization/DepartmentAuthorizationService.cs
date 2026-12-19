using System.Security.Claims;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;

namespace Relay.Core.Features.Departments.Authorization;

public sealed class DepartmentAuthorizationService(IUnitOfWork unitOfWork) : IDepartmentAuthorizationService
{
    public async Task<bool> CanAdministerDepartmentAsync(int departmentId, ClaimsPrincipal user)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        return await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId, callerGuid);
    }
}
