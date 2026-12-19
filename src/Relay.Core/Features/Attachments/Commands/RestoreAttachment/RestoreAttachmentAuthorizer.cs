using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;

namespace Relay.Core.Features.Attachments.Commands.RestoreAttachment;

public sealed class RestoreAttachmentAuthorizer(ICurrentUserPrincipal currentUser) : IAuthorizer<RestoreAttachmentCommand>
{
    public Task<AuthorizationResult> AuthorizeAsync(RestoreAttachmentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return Task.FromResult(AuthorizationResult.Fail("Authentication required."));

        return Task.FromResult(user.IsSuperAdmin()
            ? AuthorizationResult.Success()
            : AuthorizationResult.Fail("Only a super-admin may restore an attachment."));
    }
}
