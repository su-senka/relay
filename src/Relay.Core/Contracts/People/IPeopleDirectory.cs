using Relay.Core.Common;

namespace Relay.Core.Contracts.People;

// People as the app knows them: the profile is copied from the identity provider at sign-in,
// department membership is managed in the app.
public interface IPeopleDirectory
{
    // Same-department people first.
    Task<IEnumerable<DirectoryPerson>> SearchAsync(string nameQuery, int maxTake, int departmentCode);

    // Returns a placeholder for an unknown id, so a deleted or never-signed-in person still renders.
    Task<DirectoryPerson> GetPersonAsync(Guid guid);

    async Task<IReadOnlyList<DirectoryPerson>> GetPeopleAsync(IReadOnlyCollection<Guid> guids)
        => await Task.WhenAll(guids.Distinct().Select(GetPersonAsync));

    void Invalidate(Guid guid);
}
