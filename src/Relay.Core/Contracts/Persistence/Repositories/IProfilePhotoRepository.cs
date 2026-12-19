using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IProfilePhotoRepository
{
    Task<int> UpsertAsync(Guid personGuid, byte[] bytes, string contentType, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid personGuid, CancellationToken cancellationToken = default);

    Task<ProfilePhoto?> GetAsync(Guid personGuid, CancellationToken cancellationToken = default);

    Task<int?> GetVersionAsync(Guid personGuid, CancellationToken cancellationToken = default);

    Task<Dictionary<Guid, int>> GetVersionsAsync(IReadOnlyCollection<Guid> personGuids, CancellationToken cancellationToken = default);
}
