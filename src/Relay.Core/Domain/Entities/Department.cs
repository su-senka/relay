namespace Relay.Core.Domain.Entities;

public class Department
{
    public int Id { get; set; }
    public int Code { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string Abbreviation { get; set; } = string.Empty;
    public Configuration Configuration { get; set; } = null!;
    public List<AssignmentDepartment> AssignmentDepartments { get; set; } = [];
    public List<Assignment> PrimaryAssignments { get; set; } = [];
    public List<Section> Sections { get; set; } = [];
    public List<Category> Categories { get; set; } = [];
    public List<Person> Members { get; set; } = [];
    public List<ReservedNumber> ReservedNumbers { get; set; } = [];
    public List<Person> Admins { get; set; } = [];
    public List<Position> Positions { get; set; } = [];
}
