using System.Text.Json.Serialization;

namespace Relay.Core.Features.Attachments.Contracts.Commands.AddAttachment;

[Serializable]
public class AddAttachmentRequest
{
    /// <summary>Ignored: the server sets the upload time (DATA-04).</summary>
    [JsonPropertyName("dateInserted")]
    public DateTime DateInserted { get; set; }

    [JsonPropertyName("assignmentId")]
    public int AssignmentId { get; set; }

    [JsonPropertyName("authorGuid")]
    public string AuthorGuid { get; set; } = string.Empty;

    [JsonPropertyName("year")]
    public int Year { get; set; }

    [JsonPropertyName("departmentCode")]
    public int DepartmentCode { get; set; }

    [JsonPropertyName("overwrite")]
    public bool Overwrite { get; set; }
}
