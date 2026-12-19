using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.CopyToNextYear;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class CopyToNextYearAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<CopyToNextYearCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(CopyToNextYearCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        foreach (var item in request.Data.AssignmentsTransferDataBo)
        {
            if (!await authorizationService.CanEditAssignmentAsync(item.Id, user))
                return AuthorizationResult.Fail("You are not authorized to transfer one or more of these assignments.");
        }

        return AuthorizationResult.Success();
    }
}
