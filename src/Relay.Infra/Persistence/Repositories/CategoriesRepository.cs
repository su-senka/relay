using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class CategoriesRepository(RelayContext context) : ICategoriesRepository
{
    public async Task AddAsync(Category sender)
    {
        await context.Categories.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    public async Task<List<Category>> GetAllCategoriesAsync(int departmentId)
    {
        var categories = await context.Categories.Where(x => x.DepartmentId == departmentId).Select(x => new Category { Id = x.Id, Name = x.Name, TotalAssignments = x.Assignments.Count() })
            .ToListAsync();

        return categories;
    }

    public async Task<Category> GetByIdAsync(int id)
    {
        var category = await context.Categories.SingleAsync(x => x.Id == id);
        return category ?? throw new ArgumentNullException(nameof(id));
    }

    public async Task<bool> NameExistsAsync(string name, int departmentId)
    {
        var exists = await context.Categories.AnyAsync(x => x.DepartmentId == departmentId && x.Name.Trim().ToLower() == name.Trim().ToLower());

        return exists;
    }

    public async Task<bool> AnyAssignmentsAsync(int id)
        => await context.Assignments.AnyAsync(a => a.CategoryId == id);

    public async Task<int?> GetDepartmentIdAsync(int id)
        => await context.Categories.Where(x => x.Id == id).Select(x => (int?)x.DepartmentId).FirstOrDefaultAsync();

    public async Task DeleteAsync(Category category)
    {
        context.Categories.Remove(category);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Category sender)
    {
        context.Categories.Update(sender);
        await context.SaveChangesAsync();
    }
}
