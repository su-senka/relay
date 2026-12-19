using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface ICategoriesRepository
{
    Task<Category> GetByIdAsync(int id);
    Task<List<Category>> GetAllCategoriesAsync(int departmentId);
    Task<bool> NameExistsAsync(string name, int departmentId);

    Task AddAsync(Category category);
    Task UpdateAsync(Category ctr);
}
