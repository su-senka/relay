using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Commands.InlineEdit;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// The inline edits are edits: whoever may edit the task may make them.
/// Changing the Responsible is narrower.
/// </summary>
public sealed class InlineEditAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService)
    : IAuthorizer<PatchAssignmentCommand>,
      IAuthorizer<AddAssignmentPersonCommand>,
      IAuthorizer<RemoveAssignmentPersonCommand>,
      IAuthorizer<SetAssignmentSolverCommand>,
      IAuthorizer<AddAssignmentTagCommand>,
      IAuthorizer<RemoveAssignmentTagCommand>,
      IAuthorizer<AddAssignmentSectionCommand>,
      IAuthorizer<RemoveAssignmentSectionCommand>
{
    private Task<AuthorizationResult> Edit(int id)
        => AssignmentWriteGuard.AuthorizeAsync(currentUser, authorizationService, id, "edit this assignment");

    public async Task<AuthorizationResult> AuthorizeAsync(PatchAssignmentCommand request, CancellationToken cancellationToken)
    {
        var write = await Edit(request.Id);
        if (!write.IsAuthorized)
            return write;

        if (request.Request.ResponsibleGuid?.To is Guid responsible
            && !await authorizationService.CanChangeResponsibleAsync(request.Id, responsible, currentUser.Principal!))
            return AuthorizationResult.Fail("You are not authorized to change the Responsible of this assignment.");

        return write;
    }

    public Task<AuthorizationResult> AuthorizeAsync(AddAssignmentPersonCommand request, CancellationToken cancellationToken) => Edit(request.Id);
    public Task<AuthorizationResult> AuthorizeAsync(RemoveAssignmentPersonCommand request, CancellationToken cancellationToken) => Edit(request.Id);
    public Task<AuthorizationResult> AuthorizeAsync(SetAssignmentSolverCommand request, CancellationToken cancellationToken) => Edit(request.Id);
    public Task<AuthorizationResult> AuthorizeAsync(AddAssignmentTagCommand request, CancellationToken cancellationToken) => Edit(request.Id);
    public Task<AuthorizationResult> AuthorizeAsync(RemoveAssignmentTagCommand request, CancellationToken cancellationToken) => Edit(request.Id);
    public Task<AuthorizationResult> AuthorizeAsync(AddAssignmentSectionCommand request, CancellationToken cancellationToken) => Edit(request.Id);
    public Task<AuthorizationResult> AuthorizeAsync(RemoveAssignmentSectionCommand request, CancellationToken cancellationToken) => Edit(request.Id);
}
