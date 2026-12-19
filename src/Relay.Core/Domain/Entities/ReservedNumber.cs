using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Domain.Entities;

public class ReservedNumber
{
    [Key]
    public Guid ReservationId { get; set; }
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public int? AssignmentId { get; set; }
    public Assignment? Assignment { get; set; }
    public Guid OwnerId { get; set; }
    public Person Owner { get; set; } = null!;
    [Range(1, 999)]
    public short Number { get; set; }
    public int Year { get; set; }
    [MaxLength(2000)]
    public string Note { get; set; } = string.Empty;
}
