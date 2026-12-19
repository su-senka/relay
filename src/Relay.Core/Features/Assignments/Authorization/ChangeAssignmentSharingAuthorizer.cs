using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class ChangeAssignmentSharingAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<ChangeAssignmentSharingCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(ChangeAssignmentSharingCommand request, CancellationToken cancellationToken)
        => AssignmentWriteGuard.AuthorizeAsync(currentUser, authorizationService, request.Request.AssignmentId, "change sharing for this assignment");
}
