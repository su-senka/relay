using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Attachments.Authorization;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Attachments.Queries.ExportAttachments;

/// <summary>The export shows what the list shows, so the list's rules apply.</summary>
public sealed class ExportAttachmentsAuthorizer(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization) : IAuthorizer<ExportAttachmentsQuery>
{
    public Task<AuthorizationResult> AuthorizeAsync(ExportAttachmentsQuery request, CancellationToken cancellationToken)
        => new GetPagedAttachmentsAuthorizer(currentUser, departmentAuthorization)
            .Authorize(request.Filters?.DepartmentId, request.Filters is null);
}
