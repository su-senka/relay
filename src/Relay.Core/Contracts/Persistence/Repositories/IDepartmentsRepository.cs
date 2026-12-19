using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IDepartmentsRepository
{
    Task AddAsync(Department newDepartmentDb);
    Task<List<Department>> GetAllAsync();
    Task<IEnumerable<int>> GetAllIdsAsync(string filter);
    Task<Department> GetByIdAsync(int departmentId);
    Task<Department?> GetByDepartmentCodeAsync(int departmentCodeClaim);
    Task<Department?> GetUsersDepartmentAsync(Guid guid);
    Task<IEnumerable<Department>> SearchByCodeAsync(string value, int autoCompleteAmount);
    Task UpdateAsync(Department department);
    Task<bool> IsDepartmentAdminAsync(int departmentId, Guid userGuid);
    /// <summary>True when the person administers any department the task is listed under (primary or shared in).</summary>
    Task<bool> IsAdminOfAnySharedDepartmentAsync(int assignmentId, Guid userGuid);
    /// <summary>The Ids of every department the person administers (the DepartmentAdmins table, not a claim).</summary>
    Task<IReadOnlyList<int>> GetAdministeredDepartmentIdsAsync(Guid userGuid, CancellationToken ct = default);
}
