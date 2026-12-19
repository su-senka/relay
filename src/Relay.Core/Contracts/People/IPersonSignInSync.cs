namespace Relay.Core.Contracts.People;

public sealed record SignedInProfile(Guid Id, string DisplayName, string Email, string Username);

public interface IPersonSignInSync
{
    // Creates or refreshes the person from the token and returns their department code, if any.
    Task<int?> SyncAsync(SignedInProfile profile, CancellationToken cancellationToken = default);

    // Call after changing someone's department, so their next request sees it.
    void Forget(Guid personId);
}
