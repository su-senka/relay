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
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    /// <summary>Level 1: the position holder as "ABBR – Position", null without one (no Responsible there).</summary>
    public string? PositionLabel { get; set; }
    /// <summary>Level 2+: the Responsible's name.</summary>
    public string? OwnerName { get; set; }
    public List<string> SolverNames { get; set; } = [];
    public List<string> CoworkerNames { get; set; } = [];
    public List<string> InformedNames { get; set; } = [];
    public List<int> DepartmentCodes { get; set; } = [];
    public string DepartmentText { get; set; } = string.Empty;
}
