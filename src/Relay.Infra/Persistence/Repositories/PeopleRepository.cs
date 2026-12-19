using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class PeopleRepository(RelayContext context, ILogger<PeopleRepository> logger) : IPeopleRepository
{
    public async Task<bool> TryCreateAsync(string? guidString)
    {
        var guid = new Guid(guidString ?? Guid.Empty.ToString());

        if (guidString is null || guid == Guid.Empty)
            return false;

        if (await ExistsByGuidAsync(guidString))
            return false;

        var person = new Person { GUID = guid };

        await context.People.AddAsync(person);
        await context.SaveChangesAsync();

        logger.LogInformation("New account created, GUID: {0}", guid);

        return true;
    }

    public async Task<bool> ExistsByGuidAsync(string guid)
    {
        return await context.People.AnyAsync(x => x.GUID == new Guid(guid));
    }

    public async Task<Person> GetByGuidAsync(Guid guid)
    {
        var person = await context.People.Include(p => p.AssignmentPeople)
            .SingleOrDefaultAsync(x => x.GUID == guid) ?? throw new Exception();

        return person;
    }

    public async Task<Person> GetByGuidIncludePinnedAsync(Guid guid)
    {
        var person = await context.People
            .Include(p => p.PinnedAssignments)
            .SingleOrDefaultAsync(x => x.GUID == guid) ?? throw new Exception();

        return person;
    }

    public async Task UpdateAsync(Person sender)
    {
        context.People.Update(sender);
        await context.SaveChangesAsync();
    }

    public async Task<bool> IsPersonManagerOrDeputyAsync(Guid userGuid, int departmentId)
    {
        return await context.Positions
            .Include(x => x.Manager)
            .AnyAsync(x => x.DepartmentId == departmentId && (x.ManagerGuid == userGuid || x.Manager.DeputyGuid == userGuid));
    }

    public async Task<Person> GetByGuidWithDepartmentAsync(Guid guid)
    {
        var person = await context.People
            .Include(p => p.Department)
            .SingleOrDefaultAsync(x => x.GUID == guid)
            ?? throw new KeyNotFoundException($"Person with GUID '{guid}' was not found.");

        return person;
    }

    public async Task<Dictionary<Guid, Person>> GetByGuidsAsync(IEnumerable<Guid> guids)
    {
        var uniqueGuids = guids.Distinct().ToList();

        return await context.People
            .Where(p => uniqueGuids.Contains(p.GUID))
            .ToDictionaryAsync(p => p.GUID);
    }
}
