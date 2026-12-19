using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Domain.Entities;

public class Position
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public Guid ManagerGuid { get; set; }
    public Person Manager { get; set; } = null!;
    [MaxLength(500)]
    public string Abbreviation { get; set; } = string.Empty;
    [MaxLength(500)]
    public string PositionName { get; set; } = string.Empty;
}
