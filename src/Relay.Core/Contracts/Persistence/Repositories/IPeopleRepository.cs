using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IPeopleRepository
{
    Task<bool> TryCreateAsync(string? guidString);

    Task<bool> ExistsByGuidAsync(string guid);

    Task<Person> GetByGuidAsync(Guid guid);

    Task<Person> GetByGuidIncludePinnedAsync(Guid guid);

    Task<bool> IsPersonManagerOrDeputyAsync(Guid userGuid, int departmentId);

    Task UpdateAsync(Person sender);

    Task<Person> GetByGuidWithDepartmentAsync(Guid guid);

    Task<Dictionary<Guid, Person>> GetByGuidsAsync(IEnumerable<Guid> guids);
}
