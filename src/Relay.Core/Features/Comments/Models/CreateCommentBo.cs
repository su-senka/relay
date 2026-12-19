using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Relay.Core.Features.Comments.Models;

public class CreateCommentBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    [JsonPropertyName("assignmentId")]
    public int AssignmentId { get; set; }

    [ForeignKey("authorGuid")]
    public string AuthorGuid { get; set; } = string.Empty;
}
