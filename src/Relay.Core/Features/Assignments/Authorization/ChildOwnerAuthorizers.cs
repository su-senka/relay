using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.ReassignChildrenOwner;
using Relay.Core.Features.Assignments.Queries.CountChildrenOwnedBy;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// The sub-task change after a Solver change is authorized on the parent as <c>PUT {id}/solver</c>
/// is (whoever may edit it); each sub-task is checked again as the inline Responsible edit would
///.
/// </summary>
public sealed class ChildOwnerAuthorizers(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService)
    : IAuthorizer<ReassignChildrenOwnerCommand>,
      IAuthorizer<CountChildrenOwnedByQuery>
{
    private Task<AuthorizationResult> Edit(int id)
        => AssignmentWriteGuard.AuthorizeAsync(currentUser, authorizationService, id, "edit this assignment");

    public Task<AuthorizationResult> AuthorizeAsync(ReassignChildrenOwnerCommand request, CancellationToken cancellationToken) => Edit(request.ParentId);
    public Task<AuthorizationResult> AuthorizeAsync(CountChildrenOwnedByQuery request, CancellationToken cancellationToken) => Edit(request.ParentId);
}
