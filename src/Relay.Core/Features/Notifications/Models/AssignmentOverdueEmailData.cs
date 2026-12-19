namespace Relay.Core.Features.Notifications.Models;

/// <summary>The one overdue reminder.</summary>
public class AssignmentOverdueEmailData
{
    public string AssignmentUri { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string DateOfExpectedCompletion { get; set; } = string.Empty;
}
