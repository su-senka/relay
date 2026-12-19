namespace Relay.Core.Domain.Entities;

public class Configuration
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public bool AuthorizeAssignmentAccess { get; set; } = false;
    public bool AuthorizeAssignmentEdit { get; set; } = false;
}
