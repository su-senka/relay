namespace Relay.Core.Features.Notifications.Models;

public class AssignmentDueEmailData
{
    public string AssignmentUri { get; set; } = string.Empty;
    public int DayBeforeDue { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string DateOfExpectedCompletion { get; set; } = string.Empty;
}
