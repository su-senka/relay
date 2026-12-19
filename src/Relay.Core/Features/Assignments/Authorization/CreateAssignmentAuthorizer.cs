using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class CreateAssignmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<CreateAssignmentCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(CreateAssignmentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        var parentId = request.Request.ParentId;
        if (parentId is null)
            return AuthorizationResult.Success();

        return await authorizationService.CanEditAssignmentAsync(parentId.Value, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("You are not authorized to create a sub-assignment under this parent.");
    }
}
