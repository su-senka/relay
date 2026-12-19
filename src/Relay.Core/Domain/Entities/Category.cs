using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Relay.Core.Domain.Entities;

public class Category
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    [MaxLength(1000)]
    public string Name { get; set; } = null!;
    public List<Assignment> Assignments { get; set; } = [];
    [NotMapped]
    public int TotalAssignments { get; set; }
}
