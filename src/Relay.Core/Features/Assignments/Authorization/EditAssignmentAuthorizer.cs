using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.EditAssignment;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class EditAssignmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<EditAssignmentCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(EditAssignmentCommand request, CancellationToken cancellationToken)
        => AssignmentWriteGuard.AuthorizeAsync(currentUser, authorizationService, request.Request.Id, "edit this assignment");
}
