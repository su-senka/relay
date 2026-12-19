using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class ReviewAssignmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<ReviewAssignmentCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(ReviewAssignmentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        var assignmentId = request.Request.Id;

        if (request.Request.Action == ReviewAction.Submit)
        {
            return await authorizationService.CanSubmitForReviewAsync(assignmentId, user)
                ? AuthorizationResult.Success()
                : AuthorizationResult.Fail("Only a solver on this assignment can submit it for review.");
        }

        return await authorizationService.CanApproveReviewAsync(assignmentId, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("Only the responsible person can approve or reject this review.");
    }
}
