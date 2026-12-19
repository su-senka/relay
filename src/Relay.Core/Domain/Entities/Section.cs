using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Relay.Core.Domain.Entities;

public class Section
{
    public int Id { get; set; }

    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    [MaxLength(1000)]
    public string Name { get; set; } = null!;
    public List<Assignment> Assignments { get; set; } = [];
    [NotMapped]
    public int TotalAssignments { get; set; }
    [NotMapped]
    public int TotalCompletedAssignments { get; set; }
    [NotMapped]
    public int TotalLateAssignments { get; set; }

    public override bool Equals(object? obj)
    {
        if (obj == null)
            return false;

        var section = (Section)obj;
        var isEqual = Id == section.Id;

        return isEqual;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}
