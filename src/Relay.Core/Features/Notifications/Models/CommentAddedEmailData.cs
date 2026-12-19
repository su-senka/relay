namespace Relay.Core.Features.Notifications.Models;

public class CommentAddedEmailData
{
    public int Year { get; set; }
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string AssignmentUri { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string CommentText { get; set; } = string.Empty;
    public string DateCreated { get; set; } = string.Empty;
}
