using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Domain.Entities;

public class Attachment
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;
    public Guid AuthorGuid { get; set; }
    public Person Author { get; set; } = null!;
    [MaxLength(3000)]
    public required string Name { get; set; }
    [MaxLength(1000)]
    public required string ContentType { get; set; }
    public DateTime DateInserted { get; set; }
    public DateTime? DateDeleted { get; set; }

    public DateTime? DateModified { get; set; }

    public Guid? ModifiedByGuid { get; set; }
    [MaxLength(1000)]
    public required string FilePath { get; set; }
    public string Note { get; set; } = string.Empty;
    public bool IsHidden { get; set; }
    /// <summary>File size in bytes. Null = not measured yet.</summary>
    public long? SizeBytes { get; set; }
}
