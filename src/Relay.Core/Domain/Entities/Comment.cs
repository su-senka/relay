using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Domain.Entities;

public class Comment
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;
    public Guid AuthorGuid { get; set; }
    public Person Author { get; set; } = null!;
    public DateTime DateCreated { get; set; }
    [MaxLength(10000)]
    public string Text { get; set; } = null!;
}
