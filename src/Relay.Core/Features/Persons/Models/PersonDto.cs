using System.Text.Json.Serialization;

namespace Relay.Core.Features.Persons.Models;

public class PersonDto
{
    [JsonPropertyName("displayName")]
    public string DisplayName { get; init; } = string.Empty;

    [JsonPropertyName("guid")]
    public string Guid { get; init; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; init; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; init; } = string.Empty;

    public override bool Equals(object? obj)
    {
        if (obj == null)
            return false;

        var person = (PersonDto)obj;
        var isEqual = Guid == person.Guid;

        return isEqual;
    }

    public override int GetHashCode()
    {
        return Guid.GetHashCode();
    }
}
