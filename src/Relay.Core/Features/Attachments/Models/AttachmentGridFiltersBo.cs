using System.Text.Json.Serialization;
using Relay.Core.Features.Sections.Models;

namespace Relay.Core.Features.Attachments.Models;

public class AttachmentGridFiltersBo
{
    /// <summary>Null = every department; only super-admins may ask for that.</summary>
    [JsonPropertyName("departmentId")]
    public int? DepartmentId { get; set; }

    [JsonPropertyName("year")]
    public int Year { get; set; }

    [JsonPropertyName("skip")]
    public int Skip { get; set; }

    [JsonPropertyName("take")]
    public int Take { get; set; }

    [JsonPropertyName("section")]
    public SectionBo? Section { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("assignmentCode")]
    public string? AssignmentCode { get; set; }

    [JsonPropertyName("assignmentName")]
    public string? AssignmentName { get; set; }

    [JsonPropertyName("dateAssignmentAddedFrom")]
    public DateTime? DateAssignmentAddedFrom { get; set; }

    [JsonPropertyName("dateAssignmentAddedTo")]
    public DateTime? DateAssignmentAddedTo { get; set; }

    [JsonPropertyName("dateAddedFrom")]
    public DateTime? DateAddedFrom { get; set; }

    [JsonPropertyName("dateAddedTo")]
    public DateTime? DateAddedTo { get; set; }

    [JsonPropertyName("addedBy")]
    public Guid? AddedBy { get; set; }

    [JsonPropertyName("state")]
    public AttachmentStateFilter State { get; set; } = AttachmentStateFilter.Active;

    [JsonPropertyName("sort")]
    public AttachmentSort Sort { get; set; } = AttachmentSort.DateInsertedDesc;
}
