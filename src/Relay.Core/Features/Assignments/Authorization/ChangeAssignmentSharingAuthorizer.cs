using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// Adding or removing a department needs super-admin, or admin of that department who can also open the task
///. Being able to edit the task is no longer enough.
/// </summary>
public sealed class ChangeAssignmentSharingAuthorizer(
    ICurrentUserPrincipal currentUser,
    IUnitOfWork unitOfWork,
    IAssignmentVisibilityResolver visibility) : IAuthorizer<ChangeAssignmentSharingCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(ChangeAssignmentSharingCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        if (user.IsSuperAdmin())
            return AuthorizationResult.Success();

        var fail = AuthorizationResult.Fail("You are not authorized to change sharing for this department.");
        if (!user.TryGetGuid(out var callerGuid)
            || !await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(request.Request.DepartmentId, callerGuid))
            return fail;

        return await visibility.IsVisibleAsync(request.Request.AssignmentId, cancellationToken)
            ? AuthorizationResult.Success()
            : fail;
    }
}
