using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class PositionsRepository(RelayContext context) : IPositionsRepository
{
    public async Task<bool> AbbreviationExistsAsync(string abbreviation, int departmentId)
        => await context.Positions
            .AnyAsync(x => x.Abbreviation.Trim().ToUpper() == abbreviation.Trim().ToUpper() && x.DepartmentId == departmentId);

    public async Task AddAsync(Position newFunctionDb)
    {
        if (await AbbreviationExistsAsync(newFunctionDb.Abbreviation, newFunctionDb.DepartmentId))
            throw new Exception("Abbreviation exists");

        await context.Positions.AddAsync(newFunctionDb);
        await context.SaveChangesAsync();
    }

    public async Task<Position?> FindAsync(int positionId)
        => await context.Positions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == positionId);

    public async Task<IEnumerable<Position>> GetAllAsync(int departmentId)
    {
        var query = context.Positions
            .Include(x => x.Manager)
            .Include(x => x.Department).ThenInclude(x => x.Admins)
            .Include(x => x.Department).ThenInclude(x => x.Configuration)
            .Where(x => x.DepartmentId == departmentId)
            .AsQueryable();

        return await query.ToArrayAsync();
    }

    public async Task<Position> GetByIdWithIncludesAsync(int positionId)
    {
        var position = await context.Positions
            .AsTracking()
            .Include(x => x.Manager)
            .Include(x => x.Department).ThenInclude(x => x.Admins)
            .SingleAsync(x => x.Id == positionId);

        return position;
    }

    public async Task<bool> AnyAssignmentsAsync(int id)
        => await context.Assignments.AnyAsync(a => a.PositionId == id);

    public async Task DeleteAsync(Position function)
    {
        context.Positions.Remove(function);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Position updated)
    {
        context.Positions.Update(updated);
        await context.SaveChangesAsync();
    }
}
