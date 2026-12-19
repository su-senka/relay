namespace Relay.Core.Features.Notifications.Models;

/// <summary>The deadline reminder.</summary>
public class AssignmentDueEmailData
{
    public string AssignmentUri { get; set; } = string.Empty;

    /// <summary>Working days left: 1 or 3 (the n of the reminder).</summary>
    public int WorkingDays { get; set; }

    /// <summary>Calendar days from today to the deadline: 1 says "tomorrow".</summary>
    public int CalendarDays { get; set; }

    /// <summary>"1 working day left", "3 working days left".</summary>
    public string Remaining { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string DateOfExpectedCompletion { get; set; } = string.Empty;
}
