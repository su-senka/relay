using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Comments.Models;

public class CommentBo
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("dateCreated")]
    public DateTime DateCreated { get; set; }

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    [JsonPropertyName("assignmentId")]
    public int AssignmentId { get; set; }

    [ForeignKey("author")]
    public PersonDto Author { get; set; } = new();
}
