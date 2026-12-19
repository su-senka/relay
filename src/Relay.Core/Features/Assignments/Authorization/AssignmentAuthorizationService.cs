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

        var departmentId = user.TryGetDepartment(out var code) ? code : 0;
        if (await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId, callerGuid))
            return true;

        var approvers = await unitOfWork.AssignmentRepository.GetReviewApproversAsync(assignmentId);
        if (approvers is null)
            return false;

        return approvers.ResponsibleGuid == callerGuid;
    }

    public async Task<bool> CanSubmitForReviewAsync(int assignmentId, ClaimsPrincipal user)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        var departmentId = user.TryGetDepartment(out var code) ? code : 0;
        if (await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId, callerGuid))
            return true;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(assignmentId);
        return assignment.AssignmentPeople.Any(p =>
            p.Relationship == Relationship.Solver
            && (p.PersonGuid == callerGuid || p.Person.DeputyGuid == callerGuid));
    }

    [Obsolete("Use CanWriteAttachmentsAsync for mutations or CanReadAttachmentsAsync for read access.")]
    public async Task<bool> IsAuthorizedAsync(int assignmentId, ClaimsPrincipal user)
    {
        return await CanWriteAttachmentsAsync(assignmentId, user);
    }

    private static async Task<bool> AuthorizeByAssignmentPolicyAsync(
        int assignmentId,
        ClaimsPrincipal user,
        Func<int, int, Guid, Task<bool>> authorize)
    {
        if (user.IsSuperAdmin())
            return true;

        if (!user.TryGetGuid(out var callerGuid))
            return false;

        var departmentId = user.TryGetDepartment(out var code) ? code : 0;

        return await authorize(assignmentId, departmentId, callerGuid);
    }

    public async Task<bool> AuthorizeAssignmentRead(int assId, int departmentId, Guid userGuid)
    {
        if (await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId, userGuid))
            return true;

        if (await AuthorizeAssignmentEdit(assId, departmentId, userGuid))
            return true;

        return await unitOfWork.AssignmentRepository.HasDirectParticipationInRootTreeAsync(assId, userGuid);
    }

    public async Task<bool> AuthorizeAssignmentEdit(int assId, int departmentId, Guid userGuid)
    {
        if (await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId, userGuid))
            return true;

        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(assId);
        await unitOfWork.PeopleRepository.GetByGuidAsync(userGuid);

        if (assignment.ResponsibleGuid == userGuid)
            return true;

        var involved = assignment.AssignmentPeople.Select(x => x.Person).ToList();
        involved.Add(assignment.CreatedBy);

        if (assignment.ParentId == null)
        {
            var isManager = await unitOfWork.PeopleRepository.IsPersonManagerOrDeputyAsync(userGuid, departmentId);
            if (isManager)
                return true;
        }

        if (involved.Any(x => x.GUID == userGuid || x.DeputyGuid == userGuid))
            return true;

        return await unitOfWork.AssignmentRepository.IsResponsiblePersonOrDeputyOfPrimaryAssignment(userGuid, assId);
    }
}
