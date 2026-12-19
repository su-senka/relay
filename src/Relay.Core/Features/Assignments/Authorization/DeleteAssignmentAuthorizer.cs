using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.DeleteAssignment;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class DeleteAssignmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<DeleteAssignmentCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(DeleteAssignmentCommand request, CancellationToken cancellationToken)
        => AssignmentWriteGuard.AuthorizeAsync(currentUser, authorizationService, request.Id, "delete this assignment");
}
