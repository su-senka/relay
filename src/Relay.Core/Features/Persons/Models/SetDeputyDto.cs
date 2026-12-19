using System.Text.Json.Serialization;

namespace Relay.Core.Features.Persons.Models;

public class SetDeputyDto
{
    [JsonPropertyName("delegatorGuid")]
    public Guid DelegatorGuid { get; init; }

    [JsonPropertyName("newDeputy")]
    public PersonDto? NewDeputy { get; init; }
}
