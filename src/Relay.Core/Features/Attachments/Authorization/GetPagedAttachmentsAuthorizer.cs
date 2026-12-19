using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Features.Attachments.Queries.GetPagedAttachments;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Attachments.Authorization;

/// <summary>
/// The attachment grid lists every attachment of a department, past task visibility, so it is an admin
/// view: app admin, or department admin of the requested department. No department
/// (<c>DepartmentId</c> null) means all of them, which only an app admin may ask for.
/// </summary>
public sealed class GetPagedAttachmentsAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<GetPagedAttachmentsQuery>
{
    public Task<AuthorizationResult> AuthorizeAsync(GetPagedAttachmentsQuery request, CancellationToken cancellationToken)
        => Authorize(request.Filters?.DepartmentId, request.Filters is null);

    internal Task<AuthorizationResult> Authorize(int? departmentId, bool noFilters = false)
    {
        if (noFilters)
            return Task.FromResult(AuthorizationResult.Fail("You are not authorized to list this department's attachments."));

        if (departmentId is null)
        {
            var user = currentUser.Principal;
            return Task.FromResult(user?.Identity?.IsAuthenticated == true && user.IsSuperAdmin()
                ? AuthorizationResult.Success()
                : AuthorizationResult.Fail("Only an app admin may list the attachments of all departments."));
        }

        return DepartmentAdminGuard.AuthorizeAsync(currentUser, departmentAuthorization, departmentId.Value,
            "list this department's attachments");
    }
}
