using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Extensions;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Teams;

/// <summary>
/// Who may see and keep a department's teams. The people of
/// the department (their department claim), its admins and app admins see all of them; a member from another
/// department sees the teams they are in. Its admins and app admins keep them.
/// </summary>
public interface ITeamAccess
{
    /// <summary>Whether the caller sees every team of the department, not only the ones they are in.</summary>
    Task<bool> SeesDepartmentTeamsAsync(int departmentId, CancellationToken ct = default);

    Task<bool> CanManageAsync(int departmentId, CancellationToken ct = default);

    /// <summary>The team, or <see cref="KeyNotFoundException"/> when it is gone or not the caller's to see.</summary>
    Task<TeamSummary> GetReadableAsync(int id, CancellationToken ct = default);

    Guid CallerGuid { get; }
}

public sealed class TeamAccess(
    ICurrentUserPrincipal currentUser,
    IDepartmentAuthorizationService departmentAuthorization,
    IUnitOfWork unitOfWork,
    ITeamRepository teams) : ITeamAccess
{
    public Guid CallerGuid => currentUser.Principal?.TryGetGuid(out var guid) == true ? guid : Guid.Empty;

    public async Task<bool> SeesDepartmentTeamsAsync(int departmentId, CancellationToken ct = default)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            return false;

        if (user.TryGetDepartment(out var ownCode) && (await unitOfWork.DepartmentRepository.GetByDepartmentCodeAsync(ownCode))?.Id == departmentId)
            return true;

        return await departmentAuthorization.CanAdministerDepartmentAsync(departmentId, user);
    }

    public async Task<bool> CanManageAsync(int departmentId, CancellationToken ct = default)
    {
        var user = currentUser.Principal;
        return user?.Identity?.IsAuthenticated == true && await departmentAuthorization.CanAdministerDepartmentAsync(departmentId, user);
    }

    public async Task<TeamSummary> GetReadableAsync(int id, CancellationToken ct = default)
    {
        var team = await teams.GetSummaryAsync(id, ct);
        if (team is not null
            && (await SeesDepartmentTeamsAsync(team.DepartmentId, ct) || await teams.IsMemberAsync(id, CallerGuid, ct)))
            return team;

        throw new KeyNotFoundException($"Team {id} not found.");
    }
}
