using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Commands.Links;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// A "Related to" link belongs to both tasks: whoever may edit either of
/// them may add or remove it. Seeing the other one is the handler's check.
/// </summary>
public sealed class AssignmentLinkAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService,
    IUnitOfWork unitOfWork)
    : IAuthorizer<AddAssignmentLinkCommand>,
      IAuthorizer<RemoveAssignmentLinkCommand>
{
    public const string Denied = "Only someone who can edit at least one of the two tasks can add or remove the link.";

    public Task<AuthorizationResult> AuthorizeAsync(AddAssignmentLinkCommand request, CancellationToken cancellationToken)
        => EitherAsync(request.Id, request.TargetId);

    public async Task<AuthorizationResult> AuthorizeAsync(RemoveAssignmentLinkCommand request, CancellationToken cancellationToken)
    {
        var link = await AssignmentLinkHandler.LinkOfAsync(unitOfWork, request.Id, request.LinkId, cancellationToken);
        return await EitherAsync(request.Id, link.OtherThan(request.Id));
    }

    private async Task<AuthorizationResult> EitherAsync(int one, int other)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        return await authorizationService.CanEditAssignmentAsync(one, user)
               || await authorizationService.CanEditAssignmentAsync(other, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail(Denied);
    }
}
