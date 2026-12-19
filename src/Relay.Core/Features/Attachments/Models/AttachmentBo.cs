using System.Text.Json.Serialization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Attachments.Models;

public class AttachmentBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("safeFileName")]
    public string SafeFileName { get; set; } = null!;

    [JsonPropertyName("isHidden")]
    public bool IsHidden { get; set; }

    [JsonPropertyName("contentType")]
    public string ContentType { get; set; } = string.Empty;

    [JsonPropertyName("dateInserted")]
    public DateTime DateInserted { get; set; }

    [JsonPropertyName("dateModified")]
    public DateTime? DateModified { get; set; }

    [JsonPropertyName("assignmentId")]
    public int AssignmentId { get; set; }

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("author")]
    public PersonDto Author { get; set; } = new();

    [JsonPropertyName("assignment")]
    public AssignmentBaseData Assignment { get; set; } = new();
}
