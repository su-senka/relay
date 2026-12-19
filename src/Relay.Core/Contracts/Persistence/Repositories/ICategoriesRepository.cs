using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface ICategoriesRepository
{
    Task<Category> GetByIdAsync(int id);
    Task<List<Category>> GetAllCategoriesAsync(int departmentId);
    Task<bool> NameExistsAsync(string name, int departmentId);

    Task AddAsync(Category category);
    Task UpdateAsync(Category ctr);
    Task DeleteAsync(Category category);
    Task<bool> AnyAssignmentsAsync(int id);
    /// <summary>The department the category belongs to, or null when there is no such category.</summary>
    Task<int?> GetDepartmentIdAsync(int id);
}
