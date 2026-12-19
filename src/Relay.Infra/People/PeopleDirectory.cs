using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.People;

// Read handlers resolve many people concurrently (Task.WhenAll), so every lookup runs on its own
// short-lived context, and profiles are cached: they only change at sign-in.
public sealed class PeopleDirectory(IDbContextFactory<RelayContext> contextFactory, IMemoryCache cache) : IPeopleDirectory
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);

    public async Task<DirectoryPerson> GetPersonAsync(Guid guid)
    {
        if (cache.TryGetValue(Key(guid), out DirectoryPerson? cached) && cached is not null)
            return cached;

        await using var db = await contextFactory.CreateDbContextAsync();
        var person = await db.People.AsNoTracking()
            .Where(p => p.GUID == guid)
            .Select(p => new DirectoryPerson
            {
                Guid = p.GUID.ToString(),
                DisplayName = p.DisplayName,
                Email = p.Email ?? string.Empty,
                Username = p.Username,
            })
            .SingleOrDefaultAsync();

        person ??= DirectoryPerson.NotFound(guid);
        cache.Set(Key(guid), person, CacheLifetime);
        return person;
    }

    public async Task<IEnumerable<DirectoryPerson>> SearchAsync(string nameQuery, int maxTake, int departmentCode)
    {
        var term = nameQuery.Trim();
        if (term.Length == 0)
            return [];

        await using var db = await contextFactory.CreateDbContextAsync();
        return await db.People.AsNoTracking()
            .Where(p => p.DisplayName.Contains(term) || (p.Email != null && p.Email.Contains(term)) || p.Username.Contains(term))
            .OrderBy(p => p.Department != null && p.Department.Code == departmentCode ? 0 : 1)
            .ThenBy(p => p.DisplayName)
            .Take(maxTake)
            .Select(p => new DirectoryPerson
            {
                Guid = p.GUID.ToString(),
                DisplayName = p.DisplayName,
                Email = p.Email ?? string.Empty,
                Username = p.Username,
            })
            .ToListAsync();
    }

    public void Invalidate(Guid guid) => cache.Remove(Key(guid));

    private static string Key(Guid guid) => $"people:{guid}";
}
