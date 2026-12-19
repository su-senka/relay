using System.Security.Claims;

namespace Relay.Core.Features.Departments.Authorization;

public interface IDepartmentAuthorizationService
{
    Task<bool> CanAdministerDepartmentAsync(int departmentId, ClaimsPrincipal user);
}
