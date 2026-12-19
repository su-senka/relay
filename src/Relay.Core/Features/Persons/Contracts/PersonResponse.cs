namespace Relay.Core.Features.Persons.Contracts;

public record PersonResponse
{
    public string Guid { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Username { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public bool Editable { get; set; } = false;
}
