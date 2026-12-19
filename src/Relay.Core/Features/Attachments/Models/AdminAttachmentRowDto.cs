using System.Text.Json.Serialization;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Attachments.Models;

/// <summary>One row of Admin → Attachments: the file, its task and what the caller may do with it.</summary>
public class AdminAttachmentRowDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("assignmentId")]
    public int AssignmentId { get; set; }

    [JsonPropertyName("assignmentCode")]
    public string AssignmentCode { get; set; } = string.Empty;

    [JsonPropertyName("assignmentName")]
    public string AssignmentName { get; set; } = string.Empty;

    [JsonPropertyName("assignmentIsLocked")]
    public bool AssignmentIsLocked { get; set; }

    [JsonPropertyName("primaryDepartmentId")]
    public int PrimaryDepartmentId { get; set; }

    [JsonPropertyName("primaryDepartmentCode")]
    public int PrimaryDepartmentCode { get; set; }

    /// <summary>The task is not primary in the requested department (it reached it by sharing). False in the all-departments view.</summary>
    [JsonPropertyName("isSharedIn")]
    public bool IsSharedIn { get; set; }

    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("contentType")]
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Null until the nightly audit job has measured a pre-issue-#1 row.</summary>
    [JsonPropertyName("sizeBytes")]
    public long? SizeBytes { get; set; }

    [JsonPropertyName("author")]
    public PersonDto Author { get; set; } = new();

    [JsonPropertyName("dateInserted")]
    public DateTime DateInserted { get; set; }

    [JsonPropertyName("dateModified")]
    public DateTime? DateModified { get; set; }

    [JsonPropertyName("isHidden")]
    public bool IsHidden { get; set; }

    [JsonPropertyName("canDelete")]
    public bool CanDelete { get; set; }

    [JsonPropertyName("canRestore")]
    public bool CanRestore { get; set; }
}

public class AdminAttachmentPageDto
{
    [JsonPropertyName("items")]
    public IReadOnlyList<AdminAttachmentRowDto> Items { get; set; } = [];

    [JsonPropertyName("total")]
    public int Total { get; set; }
}
