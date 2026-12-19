namespace Relay.Core.Features.Notifications.Models;

public class AssignmentEditedEmailData
{
    public int Year { get; set; }
    public string AssignmentUri { get; set; } = string.Empty;
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    public List<PropertyChange> PropertyChanges { get; set; } = [];

    public string RelationshipType { get; set; } = "none";

    public ParentAssignmentInfo? Parent { get; set; }

    /// <summary>"Along with the task, 3 sub-tasks were canceled too." — empty when the change carried nothing along.</summary>
    public string CascadeLine { get; set; } = string.Empty;
}

/// <summary>One person's notice of a cascade: the ancestor and the tasks of theirs it carried along.</summary>
public class CascadeEmailData
{
    public string AuthorName { get; set; } = string.Empty;
    public bool Canceled { get; set; }
    /// <summary>Null when the recipient may not open the ancestor (a lock): it is not named.</summary>
    public ParentAssignmentInfo? Ancestor { get; set; }
    public List<ParentAssignmentInfo> Assignments { get; set; } = [];
    public string Note { get; set; } = string.Empty;
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
}

public class PropertyChange
{
    public string PropertyName { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;

    /// <summary>From/To hold sanitised-on-render HTML (the description) rather than plain text.</summary>
    public bool IsRich { get; set; }
}

public class ParentAssignmentInfo
{
    public int Year { get; set; }
    public string AssignmentCode { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public string AssignmentUri { get; set; } = string.Empty;
}
