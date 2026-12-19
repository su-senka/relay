using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class ProfilePhotoRepository(RelayContext context) : IProfilePhotoRepository
{
    public async Task<int> UpsertAsync(Guid personGuid, byte[] bytes, string contentType, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var existing = await context.ProfilePhotos.SingleOrDefaultAsync(x => x.PersonGuid == personGuid, cancellationToken);

        if (existing is null)
        {
            var created = new ProfilePhoto
            {
                PersonGuid = personGuid,
                Bytes = bytes,
                ContentType = contentType,
                Version = 1,
                UpdatedUtc = now,
            };
            context.ProfilePhotos.Add(created);
            await context.SaveChangesAsync(cancellationToken);
            return created.Version;
        }

        existing.Bytes = bytes;
        existing.ContentType = contentType;
        existing.Version += 1;
        existing.UpdatedUtc = now;
        await context.SaveChangesAsync(cancellationToken);
        return existing.Version;
    }

    public async Task<bool> DeleteAsync(Guid personGuid, CancellationToken cancellationToken = default)
    {
        var rows = await context.ProfilePhotos
            .Where(x => x.PersonGuid == personGuid)
            .ExecuteDeleteAsync(cancellationToken);
        return rows > 0;
    }

    public async Task<ProfilePhoto?> GetAsync(Guid personGuid, CancellationToken cancellationToken = default) =>
        await context.ProfilePhotos
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.PersonGuid == personGuid, cancellationToken);

    public async Task<int?> GetVersionAsync(Guid personGuid, CancellationToken cancellationToken = default) =>
        await context.ProfilePhotos
            .AsNoTracking()
            .Where(x => x.PersonGuid == personGuid)
            .Select(x => (int?)x.Version)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<Dictionary<Guid, int>> GetVersionsAsync(IReadOnlyCollection<Guid> personGuids, CancellationToken cancellationToken = default)
    {
        if (personGuids.Count == 0)
            return [];

        return await context.ProfilePhotos
            .AsNoTracking()
            .Where(x => personGuids.Contains(x.PersonGuid))
            .Select(x => new { x.PersonGuid, x.Version })
            .ToDictionaryAsync(x => x.PersonGuid, x => x.Version, cancellationToken);
    }
}
