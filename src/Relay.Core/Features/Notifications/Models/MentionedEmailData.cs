namespace Relay.Core.Features.Notifications.Models;

/// <summary>The short "Mention" mail: who, which task, where; no text.</summary>
public class MentionedEmailData
{
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string AssignmentUri { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    /// <summary>"in a comment" or "in the task description".</summary>
    public string Where { get; set; } = string.Empty;
    /// <summary>The mention also added them to Informed.</summary>
    public bool Added { get; set; }
}
