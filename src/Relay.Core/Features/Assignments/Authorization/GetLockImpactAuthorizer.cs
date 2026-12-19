using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Queries.GetLockImpact;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// The disclosure preview is part of the lock flow, so it takes the same permission as locking
/// itself rather than mere read access.
/// </summary>
public sealed class GetLockImpactAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<GetLockImpactQuery>
{
    public Task<AuthorizationResult> AuthorizeAsync(
        GetLockImpactQuery request,
        CancellationToken cancellationToken)
        => AssignmentWriteGuard.AuthorizeAsync(
            currentUser, authorizationService, request.Id, "see who would lose access to this assignment");
}
