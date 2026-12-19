using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;

namespace Relay.Core.Features.Assignments.Authorization;

public sealed class AssignmentVisibilityResolver(
    ICurrentUserPrincipal currentUser,
    IUnitOfWork unitOfWork) : IAssignmentVisibilityResolver
{
    private readonly Dictionary<(int Department, bool Keyed), AssignmentVisibilityContext> _byDepartment = [];

    public Task<AssignmentVisibilityContext> ForDepartmentAsync(int departmentId, CancellationToken ct = default)
        => BuildAsync(departmentId, departmentKeyed: true, ct);

    public async Task<AssignmentVisibilityContext> ForAssignmentAsync(int assignmentId, CancellationToken ct = default)
    {
        var departmentId = await unitOfWork.AssignmentRepository.GetDepartmentIdAsync(assignmentId);

        return await BuildAsync(departmentId, departmentKeyed: false, ct);
    }

    public Task<AssignmentVisibilityContext> ForCallerAsync(CancellationToken ct = default)
        => BuildAsync(departmentId: null, departmentKeyed: false, ct);

    public async Task EnsureVisibleAsync(int assignmentId, CancellationToken ct = default)
    {
        if (!await IsVisibleAsync(assignmentId, ct))
            throw new KeyNotFoundException($"Assignment {assignmentId} was not found.");
    }

    public async Task<bool> IsVisibleAsync(int assignmentId, CancellationToken ct = default)
    {
        var context = await ForAssignmentAsync(assignmentId, ct);
        return await unitOfWork.AssignmentRepository.IsVisibleAsync(assignmentId, context);
    }

    /// <param name="departmentId">
    /// The department whose scope is being exercised, or null when the read has no department key. Lock-bypass
    /// is decided against this department so that an admin of department A browsing department B is not lock-blind
    /// in department B. With no department key the bypass covers only the tasks of the departments the caller
    /// administers (<see cref="AssignmentViewer.LockBypassDepartmentIds"/>). The department claim is a department
    /// code, not an Id, and is not used for it.
    /// </param>
    /// <param name="departmentKeyed">
    /// True for a list keyed to a department (<see cref="ForDepartmentAsync"/>): there the department-wide register is
    /// the caller's own department only (SEC-11). Reads by id and reads with no key stay org-wide.
    /// </param>
    private async Task<AssignmentVisibilityContext> BuildAsync(int? departmentId, bool departmentKeyed, CancellationToken ct)
    {
        var principal = currentUser.Principal;
        if (principal is null)
            return new AssignmentVisibilityContext(AssignmentViewer.Anonymous, [], []);

        principal.TryGetGuid(out var callerGuid);
        var isSuperAdmin = principal.IsSuperAdmin();
        var ownDepartmentCode = 0;
        var hasDepartmentScope = isSuperAdmin || principal.TryGetDepartment(out ownDepartmentCode);

        var cacheKey = (departmentId ?? 0, departmentKeyed);
        if (_byDepartment.TryGetValue(cacheKey, out var cached))
            return cached;

        if (departmentKeyed && hasDepartmentScope && !isSuperAdmin)
        {
            // SEC-11: a department's list is the department-wide register only for its own
            // members and for admins (of any department, as the UI lets them switch); anyone else sees just the
            // tasks they are involved in.
            var isAnyAdmin = callerGuid != Guid.Empty
                && (await unitOfWork.DepartmentRepository.GetAdministeredDepartmentIdsAsync(callerGuid, ct)).Count > 0;
            var ownDepartmentId = isAnyAdmin ? null : (await unitOfWork.DepartmentRepository.GetByDepartmentCodeAsync(ownDepartmentCode))?.Id;
            hasDepartmentScope = isAnyAdmin || (ownDepartmentId is not null && ownDepartmentId == departmentId);
        }

        // Decision: department admins bypass locks in the department they administer; super-admins bypass
        // everywhere. Nobody else does.
        var bypassesLocks = isSuperAdmin
            || (departmentId is > 0
                && callerGuid != Guid.Empty
                && await unitOfWork.DepartmentRepository.IsDepartmentAdminAsync(departmentId.Value, callerGuid));

        IReadOnlyList<int>? bypassDepartments = null;
        if (departmentId is null && !bypassesLocks && callerGuid != Guid.Empty)
            bypassDepartments = await unitOfWork.DepartmentRepository.GetAdministeredDepartmentIdsAsync(callerGuid, ct);

        var viewer = new AssignmentViewer(callerGuid, hasDepartmentScope, bypassesLocks, bypassDepartments is { Count: > 0 } ? bypassDepartments : null, isSuperAdmin);
        var context = await unitOfWork.AssignmentRepository.LoadVisibilityContextAsync(viewer, ct);

        _byDepartment[cacheKey] = context;

        return context;
    }
}
