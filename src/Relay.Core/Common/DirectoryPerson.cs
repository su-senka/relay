namespace Relay.Core.Common;

// A person as the app knows them. The profile is copied from the identity provider at sign-in.
public class DirectoryPerson
{
    public string DisplayName { get; init; } = string.Empty;
    public string Guid { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;

    // No People row for this id: never signed in, or deleted. Still renders, as "Unknown user".
    public bool IsNotFound { get; init; }

    public static DirectoryPerson NotFound(Guid guid) => new()
    {
        Guid = guid.ToString(),
        DisplayName = $"Unknown user ({guid.ToString()[..8]})",
        IsNotFound = true,
    };
}
