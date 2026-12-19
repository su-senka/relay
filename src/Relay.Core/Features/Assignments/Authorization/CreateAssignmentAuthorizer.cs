using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;

namespace Relay.Core.Features.Assignments.Authorization;

/// <summary>
/// A top-level task is for app admins and the admins and position holders of the caller's department; a sub-task
/// also for whoever is on the parent. Sharing a new task into departments beyond the ones the UI
/// sends (the caller's own, the creator's, the parent's) needs super-admin or admin of that department
///.
/// </summary>
public sealed class CreateAssignmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService,
    IUnitOfWork unitOfWork) : IAuthorizer<CreateAssignmentCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(CreateAssignmentCommand request, CancellationToken cancellationToken)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return AuthorizationResult.Fail("Authentication required.");

        var parentId = request.Request.ParentId;
        if (parentId is int pid)
        {
            if (!await authorizationService.CanCreateSubAssignmentAsync(pid, user))
                return AuthorizationResult.Fail("You are not authorized to create a sub-assignment under this parent.");
        }
        else if (!await authorizationService.CanCreateTopLevelAsync(user))
            return AuthorizationResult.Fail("You are not authorized to create a top-level assignment.");

        if (user.IsSuperAdmin() || request.Request.DepartmentIds.Count == 0)
            return AuthorizationResult.Success();

        var callerGuid = user.TryGetGuid(out var g) ? g : Guid.Empty;
        var allowed = new HashSet<int>();
        if (user.TryGetDepartment(out var ownCode) && (await unitOfWork.DepartmentRepository.GetByDepartmentCodeAsync(ownCode)) is { } own)
            allowed.Add(own.Id);

        if (Guid.TryParse(request.UserGuid, out var creator))
        {
            try
            {
                if ((await unitOfWork.PeopleRepository.GetByGuidWithDepartmentAsync(creator)).DepartmentId is int creatorDepartment)
                    allowed.Add(creatorDepartment);
            }
            catch (KeyNotFoundException)
            {
                // No known department for the creator: nothing extra is allowed.
            }
        }

        if (parentId is int parent)
            allowed.UnionWith(await unitOfWork.AssignmentRepository.GetAllDepartmentIdsAsync(parent));

        foreach (var departmentId in request.Request.DepartmentIds.Distinct().Where(id => !allowed.Contains(id)))
        {
            if (callerGuid == Guid.Empty || !await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId, callerGuid))
                return AuthorizationResult.Fail("You are not authorized to share this assignment into that department.");
        }

        return AuthorizationResult.Success();
    }
}
