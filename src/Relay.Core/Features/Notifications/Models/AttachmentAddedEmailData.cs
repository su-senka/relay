namespace Relay.Core.Features.Notifications.Models;

public class AttachmentAddedEmailData
{
    public int Year { get; set; }
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string AssignmentUri { get; set; } = string.Empty;
    public string AttachmentName { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string DateInserted { get; set; } = string.Empty;
}
