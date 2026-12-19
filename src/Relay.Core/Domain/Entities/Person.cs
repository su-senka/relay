namespace Relay.Core.Domain.Entities;

public class Person
{
    public Guid GUID { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    /// <summary>The e-mail address from the last sign-in (Keycloak, from AD), lower-case. Null until the person has signed in.</summary>
    public string? Email { get; set; }

    // Copied from the token at each sign-in (PersonSignInSync).
    [System.ComponentModel.DataAnnotations.MaxLength(200)]
    public string DisplayName { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.MaxLength(200)]
    public string Username { get; set; } = string.Empty;

    public DateTime? LastSignInAtUtc { get; set; }
    public Guid? DeputyGuid { get; set; }
    /// <summary>Turned the "Mention" notice off in Profilee.</summary>
    public bool MentionNoticesOff { get; set; }
    public Person? Deputy { get; set; }
    public List<Person> Delegators { get; set; } = [];
    public List<Assignment> PinnedAssignments { get; set; } = [];
    public List<Attachment> Attachments { get; set; } = [];
    public List<AssignmentPerson> AssignmentPeople { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
    public List<Department> AdministratedDepartments { get; set; } = [];
    public List<Assignment> CreatedAssignments { get; set; } = [];
    public List<ReservedNumber> OwnedReservations { get; set; } = [];
    public List<TaskUserNotification> NotificationSettings { get; set; } = [];

    public override bool Equals(object? obj)
    {
        if (obj == null)
            return false;

        var person = (Person)obj;
        var isEqual = GUID == person.GUID;

        return isEqual;
    }

    public override int GetHashCode()
    {
        return GUID.GetHashCode();
    }
}
