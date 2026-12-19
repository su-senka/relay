using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;

namespace Relay.Core.Features.Refs;

/// <summary>
/// Which departments' tasks the caller may reference with `#`: the department chosen in
/// the sidebar only. The rule lives here alone, so a later right can widen it for certain users (return
/// more departments, or null for any) without touching the lookup or the normaliser.
/// </summary>
public interface IRefScope
{
    /// <param name="chosenDepartmentId">
    /// The sidebar department (the `#` lookup). Null where the request carries none (saving a text): then every
    /// department the caller may act for.
    /// </param>
    /// <returns>The department ids; null = any department.</returns>
    /// <exception cref="UnauthorizedAccessException">The caller may not act for <paramref name="chosenDepartmentId"/>.</exception>
    Task<IReadOnlySet<int>?> ReferenceableDepartmentIdsAsync(int? chosenDepartmentId, CancellationToken ct);
}

public sealed class RefScope(ICurrentUserPrincipal currentUser, IUnitOfWork unitOfWork) : IRefScope
{
    public async Task<IReadOnlySet<int>?> ReferenceableDepartmentIdsAsync(int? chosenDepartmentId, CancellationToken ct)
    {
        var actsFor = await DepartmentsCallerActsForAsync(ct);

        if (chosenDepartmentId is not int chosen)
            return actsFor;

        if (actsFor is not null && !actsFor.Contains(chosen))
            throw new UnauthorizedAccessException($"The caller may not act for department {chosen}.");

        return new HashSet<int> { chosen };
    }

    /// <summary>
    /// The departments the sidebar lets the caller pick (<c>DepartmentProvider.tsx</c>): their own department and the departments they
    /// administer; any department (null) for a super-admin.
    /// </summary>
    private async Task<IReadOnlySet<int>?> DepartmentsCallerActsForAsync(CancellationToken ct)
    {
        var principal = currentUser.Principal;
        if (principal is null)
            return new HashSet<int>();
        if (principal.IsSuperAdmin())
            return null;

        var departments = new HashSet<int>();
        if (principal.TryGetDepartment(out int departmentCode) && await unitOfWork.DepartmentRepository.GetByDepartmentCodeAsync(departmentCode) is { } own)
            departments.Add(own.Id);
        if (principal.TryGetGuid(out var guid) && guid != Guid.Empty)
            departments.UnionWith(await unitOfWork.DepartmentRepository.GetAdministeredDepartmentIdsAsync(guid, ct));

        return departments;
    }
}
