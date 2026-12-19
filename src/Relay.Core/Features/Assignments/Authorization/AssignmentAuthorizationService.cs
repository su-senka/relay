using System.Security.Claims;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class AssignmentAuthorizationService(IUnitOfWork unitOfWork)
    : IAssignmentAuthorizationService
{
    public async Task<bool> CanReadAttachmentsAsync(int assignmentId, ClaimsPrincipal user)
    {
        return await AuthorizeByAssignmentPolicyAsync(assignmentId, user, AuthorizeAssignmentRead);
    }

    // An admin of a department the task is shared with opens its files from Admin → Attachments, read-only. Nothing else
    // about the task widens.
    public async Task<bool> CanOpenAttachmentFilesAsync(int assignmentId, ClaimsPrincipal user)
    {
        if (await CanReadAttachmentsAsync(assignmentId, user))
            return true;

        return user.TryGetGuid(out var guid)
            && await unitOfWork.DepartmentRepository.IsAdminOfAnySharedDepartmentAsync(assignmentId, guid);
    }

    public async Task<bool> CanWriteAttachmentsAsync(int assignmentId, ClaimsPrincipal user)
    {
        return await AuthorizeByAssignmentPolicyAsync(assignmentId, user, AuthorizeAssignmentEdit);
    }

    public async Task<bool> CanEditAssignmentAsync(int assignmentId, ClaimsPrincipal user)
    {
        return await AuthorizeByAssignmentPolicyAsync(assignmentId, user, AuthorizeAssignmentEdit);
    }

    public async Task<bool> CanApproveReviewAsync(int assignmentId, ClaimsPrincipal user)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        if (await IsDepartmentAdminAsync(await TaskDepartmentIdAsync(assignmentId), callerGuid))
            return true;

        var approvers = await unitOfWork.AssignmentRepository.GetReviewApproversAsync(assignmentId);
        if (approvers is null)
            return false;

        // Top level has no Responsible: the position holder (whoever holds the function now) or the creator;
        // below it the Responsible. Each with their deputy, except the creator's (see ReviewApprovers).
        return approvers.People().Contains(callerGuid);
    }

    public async Task<bool> CanChangeResponsibleAsync(int assignmentId, Guid newResponsible, ClaimsPrincipal user)
    {
        var current = await unitOfWork.AssignmentRepository.GetReviewApproversAsync(assignmentId);
        if (current is null || current.ResponsibleGuid == newResponsible)
            return true;

        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        if (current.ResponsibleGuid == callerGuid || current.CreatedByGuid == callerGuid)
            return true;

        return await IsDepartmentAdminAsync(await TaskDepartmentIdAsync(assignmentId), callerGuid);
    }

    public async Task<bool> CanSubmitForReviewAsync(int assignmentId, ClaimsPrincipal user)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        if (await IsDepartmentAdminAsync(await TaskDepartmentIdAsync(assignmentId), callerGuid))
            return true;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(assignmentId);
        return assignment.AssignmentPeople.Any(p =>
            p.Relationship == Relationship.Solver
            && (p.PersonGuid == callerGuid || p.Person.DeputyGuid == callerGuid));
    }

    public async Task<bool> CanCreateTopLevelAsync(ClaimsPrincipal user)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        // The department the create handler puts it in (ResolveDepartmentIdAsync): the creator's own.
        int? departmentId;
        try
        {
            departmentId = (await unitOfWork.PeopleRepository.GetByGuidWithDepartmentAsync(callerGuid)).DepartmentId;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }

        return departmentId is int department
            && (await IsDepartmentAdminAsync(department, callerGuid)
                || await unitOfWork.PeopleRepository.IsPersonManagerOrDeputyAsync(callerGuid, department));
    }

    public async Task<bool> CanCreateSubAssignmentAsync(int parentId, ClaimsPrincipal user)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        var departmentId = await TaskDepartmentIdAsync(parentId);

        // Edit covers the department's admin and everyone on the parent except "Informed".
        if (await AuthorizeAssignmentEdit(parentId, departmentId, callerGuid))
            return true;

        // Any position holder of the department, at any level, but not under a lock: there only the task's own
        // position holder keeps it, and edit has already let them through (SEC-04).
        return await unitOfWork.PeopleRepository.IsPersonManagerOrDeputyAsync(callerGuid, departmentId)
            && !await unitOfWork.AssignmentRepository.IsUnderLockAsync(parentId);
    }

    [Obsolete("Use CanWriteAttachmentsAsync for mutations or CanReadAttachmentsAsync for read access.")]
    public async Task<bool> IsAuthorizedAsync(int assignmentId, ClaimsPrincipal user)
    {
        return await CanWriteAttachmentsAsync(assignmentId, user);
    }

    /// <summary>
    /// The department a department admin must administer to act on the assignment: its primary department (by Id).
    /// Never the caller's <c>locality</c> claim — that carries the department code, and says nothing
    /// about which department the assignment belongs to. 0 (no department) when the assignment is missing.
    /// </summary>
    private async Task<int> TaskDepartmentIdAsync(int assignmentId)
    {
        if (_departmentIds.TryGetValue(assignmentId, out var cached))
            return cached;

        return _departmentIds[assignmentId] = await unitOfWork.AssignmentRepository.GetDepartmentIdAsync(assignmentId) ?? 0;
    }

    // The service is scoped (one per request), and neither an assignment's department nor a department's admins change
    // within a request, so these two lookups are remembered for the instance's lifetime (PERF-07). Never
    // shared across requests.
    private readonly Dictionary<int, int> _departmentIds = [];
    private readonly Dictionary<(int DepartmentId, Guid UserGuid), bool> _departmentAdmins = [];

    private async Task<bool> IsDepartmentAdminAsync(int departmentId, Guid userGuid)
    {
        if (_departmentAdmins.TryGetValue((departmentId, userGuid), out var cached))
            return cached;

        return _departmentAdmins[(departmentId, userGuid)] = await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId, userGuid);
    }

    private async Task<bool> AuthorizeByAssignmentPolicyAsync(
        int assignmentId,
        ClaimsPrincipal user,
        Func<int, int, Guid, Task<bool>> authorize)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        return await authorize(assignmentId, await TaskDepartmentIdAsync(assignmentId), callerGuid);
    }

    /// <param name="taskDepartmentId">The assignment's primary department Id (see <see cref="TaskDepartmentIdAsync"/>).</param>
    public async Task<bool> AuthorizeAssignmentRead(int assId, int taskDepartmentId, Guid userGuid)
    {
        // Decision: department admins keep their bypass, locked or not. Super-admins are already short
        // circuited by AuthorizeByAssignmentPolicyAsync.
        if (await IsDepartmentAdminAsync(taskDepartmentId, userGuid))
            return true;

        if (await AuthorizeAssignmentEdit(assId, taskDepartmentId, userGuid))
            return true;

        // Under a lock, involvement anywhere in the root tree is no longer enough: only the
        // assignment itself and its ancestors count, which is what confines a locked subtree to
        // the people who own the work above it.
        if (await unitOfWork.AssignmentRepository.IsUnderLockAsync(assId))
            return await unitOfWork.AssignmentRepository.HasDirectParticipationInAncestorChainAsync(assId, userGuid);

        return await unitOfWork.AssignmentRepository.HasDirectParticipationInRootTreeAsync(assId, userGuid);
    }

    /// <param name="taskDepartmentId">The assignment's primary department Id (see <see cref="TaskDepartmentIdAsync"/>).</param>
    public async Task<bool> AuthorizeAssignmentEdit(int assId, int taskDepartmentId, Guid userGuid)
    {
        if (await IsDepartmentAdminAsync(taskDepartmentId, userGuid))
            return true;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(assId);

        // Write = Responsible, Solver, Coworker, creator and their deputies. "Informed" only
        // reads.
        if (assignment.ResponsibleGuid == userGuid || assignment.Responsible?.DeputyGuid == userGuid)
            return true;

        var involved = assignment.AssignmentPeople
            .Where(x => x.Relationship != Relationship.Informed)
            .Select(x => x.Person)
            .ToList();
        involved.Add(assignment.CreatedBy);

        // Any position holder of the department edits its top-level tasks, but not under a lock: there only the task's
        // own position holder keeps it, through IsRootSolverOrFunctionHolderAsync below (SEC-04).
        if (assignment.ParentId == null
            && await unitOfWork.PeopleRepository.IsPersonManagerOrDeputyAsync(userGuid, taskDepartmentId)
            && !await unitOfWork.AssignmentRepository.IsUnderLockAsync(assId))
            return true;

        if (involved.Any(x => x.GUID == userGuid || x.DeputyGuid == userGuid))
            return true;

        return await unitOfWork.AssignmentRepository.IsRootSolverOrFunctionHolderAsync(userGuid, assId);
    }
}
