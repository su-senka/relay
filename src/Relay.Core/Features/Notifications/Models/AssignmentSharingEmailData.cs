namespace Relay.Core.Features.Notifications.Models;

public class AssignmentSharingEmailData
{
    public int Year { get; set; }
    public string AssignmentUri { get; set; } = string.Empty;
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;

    public string DepartmentName { get; set; } = string.Empty;
}
