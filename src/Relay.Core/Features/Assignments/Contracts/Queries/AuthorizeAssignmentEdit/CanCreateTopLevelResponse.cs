using System.Text.Json.Serialization;

namespace Relay.Core.Features.Assignments.Contracts.Queries.AuthorizeAssignmentEdit;

/// <summary>Whether the signed-in user may create a top-level task. "No" is an answer, not an error.</summary>
public class CanCreateTopLevelResponse
{
    [JsonPropertyName("canCreateTopLevel")]
    public bool CanCreateTopLevel { get; set; }
}
