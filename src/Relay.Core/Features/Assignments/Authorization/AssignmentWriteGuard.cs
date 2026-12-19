using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;

namespace Relay.Core.Features.Assignments.Authorization;

internal static class AssignmentWriteGuard
{
    public static async Task<AuthorizationResult> AuthorizeAsync(
        ICurrentUserPrincipal currentUser,
        IAssignmentAuthorizationService authorizationService,
        int assignmentId,
        string action)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        return await authorizationService.CanEditAssignmentAsync(assignmentId, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail($"You are not authorized to {action}.");
    }
}
