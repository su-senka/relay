using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Queries.GetDeleteImpact;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>The delete preview takes the right delete itself takes, for every selected task.</summary>
public sealed class GetDeleteImpactAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<GetDeleteImpactQuery>
{
    public async Task<AuthorizationResult> AuthorizeAsync(GetDeleteImpactQuery request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        foreach (var id in request.Ids.Distinct())
        {
            if (!await authorizationService.CanEditAssignmentAsync(id, user))
                return AuthorizationResult.Fail("You are not authorized to delete this assignment.");
        }

        return AuthorizationResult.Success();
    }
}
