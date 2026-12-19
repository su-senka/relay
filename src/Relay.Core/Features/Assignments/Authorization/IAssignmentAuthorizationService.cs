using System.Security.Claims;

namespace Relay.Core.Features.Assignments.Authorization;

public interface IAssignmentAuthorizationService
{
    Task<bool> CanReadAttachmentsAsync(int assignmentId, ClaimsPrincipal user);

    /// <summary>
    /// May the caller download or open (view) the attachment's file? Reading plus the admins of every
    /// department the task is shared with. Only the file-open points use it.
    /// </summary>
    Task<bool> CanOpenAttachmentFilesAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> CanWriteAttachmentsAsync(int assignmentId, ClaimsPrincipal user);

    [Obsolete("Use CanWriteAttachmentsAsync for mutations or CanReadAttachmentsAsync for read access.")]
    Task<bool> IsAuthorizedAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> CanEditAssignmentAsync(int assignmentId, ClaimsPrincipal user);

    Task<bool> CanApproveReviewAsync(int assignmentId, ClaimsPrincipal user);

    /// <summary>
    /// May the caller make <paramref name="newResponsible"/> the Responsible? True when it is no
    /// change; otherwise the current Responsible, the creator, an admin of the primary department, an app admin.
    /// </summary>
    Task<bool> CanChangeResponsibleAsync(int assignmentId, Guid newResponsible, ClaimsPrincipal user);

    Task<bool> CanSubmitForReviewAsync(int assignmentId, ClaimsPrincipal user);

    /// <summary>
    /// May the caller create a top-level task? It lands in the caller's own department, so: an app admin, an
    /// admin of that department or a position holder of it. Nobody else.
    /// </summary>
    Task<bool> CanCreateTopLevelAsync(ClaimsPrincipal user);

    /// <summary>
    /// May the caller create a sub-task under <paramref name="parentId"/>? An app admin, an admin or
    /// position holder of the parent's department (a position holder not under a lock, SEC-04), or someone who may edit
    /// the parent, i.e. is on it.
    /// </summary>
    Task<bool> CanCreateSubAssignmentAsync(int parentId, ClaimsPrincipal user);
}
