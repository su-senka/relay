using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Domain.Entities;

public class Person
{
    public Guid GUID { get; set; }

    // Copied from the identity provider's token at each sign-in.
    [MaxLength(200)]
    public string DisplayName { get; set; } = string.Empty;
    [MaxLength(320)]
    public string Email { get; set; } = string.Empty;
    [MaxLength(200)]
    public string Username { get; set; } = string.Empty;
    public DateTime? LastSignInAtUtc { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public Guid? DeputyGuid { get; set; }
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
