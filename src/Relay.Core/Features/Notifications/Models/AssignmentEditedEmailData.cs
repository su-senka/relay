namespace Relay.Core.Features.Notifications.Models;

public class AssignmentEditedEmailData
{
    public int Year { get; set; }
    public string AssignmentUri { get; set; } = string.Empty;
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public List<PropertyChange> PropertyChanges { get; set; } = [];

    public string RelationshipType { get; set; } = "none";

    public ParentAssignmentInfo? Parent { get; set; }
}

public class PropertyChange
{
    public string PropertyName { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
}

public class ParentAssignmentInfo
{
    public int Year { get; set; }
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string AssignmentUri { get; set; } = string.Empty;
}
