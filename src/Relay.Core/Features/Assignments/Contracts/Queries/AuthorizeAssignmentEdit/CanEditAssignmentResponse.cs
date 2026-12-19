using System.Text.Json.Serialization;

namespace Relay.Core.Features.Assignments.Contracts.Queries.AuthorizeAssignmentEdit;

/// <summary>Whether the signed-in user may edit an assignment. "No" is an answer, not an error.</summary>
public class CanEditAssignmentResponse
{
    [JsonPropertyName("canEdit")]
    public bool CanEdit { get; set; }
}
