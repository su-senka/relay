using System.Security.Claims;

namespace Relay.Core.Features.Assignments.Authorization;

public interface IAssignmentAuthorizationService
{
    Task<bool> CanReadAttachmentsAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> CanWriteAttachmentsAsync(int assignmentId, ClaimsPrincipal user);

    [Obsolete("Use CanWriteAttachmentsAsync for mutations or CanReadAttachmentsAsync for read access.")]
    Task<bool> IsAuthorizedAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> CanEditAssignmentAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> CanApproveReviewAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> CanSubmitForReviewAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> AuthorizeAssignmentEdit(int assignmentId, int departmentId, Guid userGuid);
}
