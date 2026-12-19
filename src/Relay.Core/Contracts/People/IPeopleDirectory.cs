using Relay.Core.Common;

namespace Relay.Core.Contracts.People;

// People as the app knows them: the profile is copied from the identity provider at sign-in,
// department membership is managed in the app.
public interface IPeopleDirectory
{
    Task<IEnumerable<DirectoryPerson>> SearchAsync(string nameQuery, int maxTake, int departmentId);

    // Returns a placeholder for an unknown id, so a deleted or never-signed-in person still renders.
    Task<DirectoryPerson> GetPersonAsync(Guid guid);

    void Invalidate(Guid guid);
}
