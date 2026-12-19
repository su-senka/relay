using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Features.Departments.Commands.AddAdminToDepartment;
using Relay.Core.Features.Departments.Commands.CreateDepartment;
using Relay.Core.Features.Departments.Commands.RemoveAdminFromDepartment;
using Relay.Core.Features.Departments.Commands.UpdateDepartment;

namespace Relay.Core.Features.Departments.Authorization;

public sealed class CreateDepartmentAuthorizer(ICurrentUserPrincipal currentUser) : IAuthorizer<CreateDepartmentCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(CreateDepartmentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return Task.FromResult(AuthorizationResult.Fail("Authentication required."));

        return Task.FromResult(user.IsSuperAdmin()
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("Only a super-admin may create a department."));
    }
}

public sealed class UpdateDepartmentAuthorizer(ICurrentUserPrincipal currentUser) : IAuthorizer<UpdateDepartmentCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(UpdateDepartmentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return Task.FromResult(AuthorizationResult.Fail("Authentication required."));

        return Task.FromResult(user.IsSuperAdmin()
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("Only a super-admin may edit a department."));
    }
}

public sealed class AddAdminToDepartmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<AddAdminToDepartmentCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(AddAdminToDepartmentCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, request.DepartmentId, "manage this department's admins");
}

public sealed class RemoveAdminFromDepartmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<RemoveAdminFromDepartmentCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(RemoveAdminFromDepartmentCommand request, CancellationToken cancellationToken)
        => DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, request.DepartmentId, "manage this department's admins");
}

internal static class DepartmentAdminGuard
{
    public static async Task<AuthorizationResult> AuthorizeAsync(
        ICurrentUserPrincipal currentUser,
        IDepartmentAuthorizationService departmentAuthorization,
        int departmentId,
        string action)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        return await departmentAuthorization.CanAdministerDepartmentAsync(departmentId, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail($"You are not authorized to {action}.");
    }

    public static async Task<AuthorizationResult> AuthorizeAsync(
        ICurrentUserPrincipal currentUser,
        IDepartmentAuthorizationService departmentAuthorization,
        Func<Task<int>> resolveDepartmentId,
        string action)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        int departmentId;
        try
        {
            departmentId = await resolveDepartmentId();
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return AuthorizationResult.Fail($"You are not authorized to {action}.");
        }

        return await departmentAuthorization.CanAdministerDepartmentAsync(departmentId, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail($"You are not authorized to {action}.");
    }
}
