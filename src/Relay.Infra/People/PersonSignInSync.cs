using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Relay.Core.Contracts.People;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.People;

// Runs on every authenticated API request, so the database is only touched once per person per
// few minutes, and written only when the token says something new.
public sealed class PersonSignInSync(
    IDbContextFactory<RelayContext> contextFactory,
    IMemoryCache cache,
    IPeopleDirectory directory,
    TimeProvider clock) : IPersonSignInSync
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    public async Task<int?> SyncAsync(SignedInProfile profile, CancellationToken cancellationToken = default)
    {
        var key = $"signin:{profile.Id}";
        if (cache.TryGetValue(key, out SyncState? state) && state is not null && state.Profile == profile)
            return state.DepartmentCode;

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var person = await db.People.Include(p => p.Department).SingleOrDefaultAsync(p => p.GUID == profile.Id, cancellationToken);

        if (person is null)
        {
            person = new Person { GUID = profile.Id };
            db.People.Add(person);
        }

        var changed = person.DisplayName != profile.DisplayName
                      || person.Email != (string.IsNullOrWhiteSpace(profile.Email) ? null : profile.Email.Trim().ToLowerInvariant())
                      || person.Username != profile.Username;

        person.DisplayName = profile.DisplayName;
        person.Email = string.IsNullOrWhiteSpace(profile.Email) ? null : profile.Email.Trim().ToLowerInvariant();
        person.Username = profile.Username;
        person.LastSignInAtUtc = clock.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(cancellationToken);

        if (changed)
            directory.Invalidate(profile.Id);

        var departmentCode = person.Department?.Code;
        cache.Set(key, new SyncState(profile, departmentCode), CacheLifetime);
        return departmentCode;
    }

    public void Forget(Guid personId) => cache.Remove($"signin:{personId}");

    private sealed record SyncState(SignedInProfile Profile, int? DepartmentCode);
}
