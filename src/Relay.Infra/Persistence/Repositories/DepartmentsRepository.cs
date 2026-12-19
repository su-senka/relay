using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class DepartmentsRepository(RelayContext context) : IDepartmentsRepository
{
    public async Task AddAsync(Department sender)
    {
        var exists = await DepartmentCodeExists(sender);

        if (exists)
            throw new ArgumentException(null, nameof(sender));

        await context.Departments.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    private async Task<bool> DepartmentCodeExists(Department sender) => await context.Departments.AnyAsync(x => x.Code == sender.Code);

    public async Task<List<Department>> GetAllAsync()
    {
        var departments = await context.Departments
            .Include(x => x.Admins)
            .Include(x => x.Configuration)
            .ToListAsync();

        return departments;
    }

    public async Task<IEnumerable<int>> GetAllIdsAsync(string filter)
    {
        var query = context.Departments.AsQueryable();

        if (filter != "_")
            query = query.Where(x => x.Code.ToString().StartsWith(filter));

        var results = await query.OrderBy(x => x.Code).Select(x => x.Id).ToListAsync();

        return results;
    }

    public async Task<List<Department>> GetAllWithIncludesAsync()
    {
        var departments = await context.Departments
            .Include(x => x.Configuration)
            .Include(x => x.PrimaryAssignments)
            .Include(x => x.Members)
            .Include(x => x.Categories)
            .Include(x => x.Sections)
            .ToListAsync();

        return departments;
    }

    public async Task<Department> GetByIdAsync(int id)
    {
        var department = await context.Departments
            .Include(x => x.Configuration)
            .Include(x => x.Admins)
            .SingleOrDefaultAsync(x => x.Id == id);

        if (department == null)
            throw new ArgumentNullException(nameof(department));

        return department;
    }

    public async Task<Department?> GetByDepartmentCodeAsync(int departmentCode)
    {
        var department = await context.Departments
            .Include(x => x.Configuration)
            .SingleOrDefaultAsync(x => x.Code == departmentCode);

        return department;
    }

    public async Task<Department?> GetUsersDepartmentAsync(Guid guid)
    {
        var department = await context.Departments
            .Include(x => x.Configuration)
            .Include(x => x.Members)
            .SingleOrDefaultAsync(x => x.Members.Any(person => person.GUID == guid));

        return department;
    }

    public async Task<IEnumerable<Department>> SearchByCodeAsync(string value, int autoCompleteAmount)
    {
        var query = context.Departments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department).ThenInclude(x => x.Admins)
            .Include(x => x.Admins)
            .OrderBy(x => x.Code)
            .AsQueryable();

        if (value != "_")
            query = query.Where(x => x.Code.ToString().Contains(value.Trim().ToLower()));

        return await query.Take(autoCompleteAmount).ToListAsync();
    }

    public async Task UpdateAsync(Department sender)
    {
        context.Departments.Update(sender);
        await context.SaveChangesAsync();
    }

    public async Task<bool> IsDepartmentAdminAsync(int departmentId, Guid userGuid)
    {
        return await context.Departments.Include(u => u.Admins)
            .AnyAsync(u => u.Id == departmentId && u.Admins.Any(a => a.GUID == userGuid));
    }
}
