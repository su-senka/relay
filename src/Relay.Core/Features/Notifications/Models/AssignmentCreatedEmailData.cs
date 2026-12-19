namespace Relay.Core.Features.Notifications.Models;

public class AssignmentCreatedEmailData
{
    public int? ParentId { get; set; }
    public int Year { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string AssignmentUri { get; set; } = string.Empty;
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ManagerOwnerString { get; set; }
    public List<string> SolverNames { get; set; } = [];
    public List<string> CoworkerNames { get; set; } = [];
    public List<string> InformedNames { get; set; } = [];
    public List<int> DepartmentCodes { get; set; } = [];
    public string DepartmentText { get; set; } = string.Empty;
}
