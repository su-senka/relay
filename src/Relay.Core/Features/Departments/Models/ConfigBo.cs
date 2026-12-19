using System.Text.Json.Serialization;

namespace Relay.Core.Features.Departments.Models;

public class ConfigBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("authorizeAssignment")]
    public bool AuthorizeAssignment { get; set; }
}
