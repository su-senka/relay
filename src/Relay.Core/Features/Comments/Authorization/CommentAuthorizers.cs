using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Comments.Commands.AddComment;
using Relay.Core.Features.Comments.Commands.RemoveComment;

namespace Relay.Core.Features.Comments.Authorization;

public sealed class AddCommentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService) : IAuthorizer<AddCommentCommand>
{
    // Anyone who may read the task may comment on it — "Informed" included, although they
    // have no write.
    public async Task<AuthorizationResult> AuthorizeAsync(AddCommentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        return await authorizationService.CanReadAttachmentsAsync(request.AssignmentId, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("You are not authorized to comment on this assignment.");
    }
}

public sealed class RemoveCommentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService,
    IUnitOfWork unitOfWork) : IAuthorizer<RemoveCommentCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(RemoveCommentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        if (!user.TryGetGuid(out var callerGuid))
            return AuthorizationResult.Fail("Authentication required.");

        Domain.Entities.Comment comment;
        try
        {
            comment = await unitOfWork.CommentsRepository.GetByIdWithAssignmentAsync(request.CommentId);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            return AuthorizationResult.Fail("You are not authorized to delete this comment.");
        }

        if (comment.AuthorGuid == callerGuid)
            return AuthorizationResult.Success();

        return await authorizationService.CanWriteAttachmentsAsync(comment.AssignmentId, user)
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("You are not authorized to delete this comment.");
    }
}
