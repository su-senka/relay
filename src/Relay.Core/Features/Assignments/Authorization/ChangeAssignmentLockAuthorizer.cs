using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentLock;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentLock;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// Decision: locking takes edit permission on the node - creator, responsible, participant, any of
/// their deputies, the department manager, department admins, or a super-admin. That does let a department manager
/// lock an unlocked top-level task; the super-admin backstop and the audit trail are what make that
/// acceptable. Once it is locked, only the task's own position holder keeps access (SEC-04).
/// </summary>
public sealed class ChangeAssignmentLockAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<ChangeAssignmentLockCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(
        ChangeAssignmentLockCommand request,
        CancellationToken cancellationToken)
        => AssignmentWriteGuard.AuthorizeAsync(
            currentUser,
            authorizationService,
            request.Request.AssignmentId,
            request.Request.Action == LockAction.Lock
                ? "lock this assignment"
                : "unlock this assignment");
}
