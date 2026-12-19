using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IPeopleRepository
{
    Task<bool> TryCreateAsync(string? guidString);

    Task<bool> ExistsByGuidAsync(string guid);

    Task<Person> GetByGuidAsync(Guid guid);

    /// <summary>Null when the person has no row yet (they have not signed in yet).</summary>
    Task<Person?> FindByGuidAsync(Guid guid);

    Task<Person> GetByGuidIncludePinnedAsync(Guid guid);

    Task<bool> IsPersonManagerOrDeputyAsync(Guid userGuid, int departmentId);

    Task UpdateAsync(Person sender);

    Task<Person> GetByGuidWithDepartmentAsync(Guid guid);

    Task<List<Guid>> GetGuidsByDepartmentAsync(int departmentId);

    Task<Dictionary<Guid, Person>> GetByGuidsAsync(IEnumerable<Guid> guids);

    /// <summary>
    /// Puts the person into the department, or into none when it is null. When they move out of
    /// another department, their admin rights on that department go with it. Does nothing when they
    /// are already there.
    /// </summary>
    Task<DepartmentMove> MoveToDepartmentAsync(Guid guid, int? departmentId);

    /// <summary>Stores the e-mail address taken from sign-in (already normalized).</summary>
    Task SetEmailAsync(Guid guid, string email);

    /// <summary>The stored address, or null when the person has none (or no row).</summary>
    Task<string?> GetEmailAsync(Guid guid);
}

public sealed record DepartmentMove(bool Moved, int? OldDepartmentId, bool OldDepartmentAdminDropped);
