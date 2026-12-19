using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Domain.Entities;

public class Assignment : IHasDomainEvents, IAuditable
{
    private Assignment() { }

    public int Id { get; set; }

    public Guid PublicId { get; private set; }

    public Guid CreatedByGuid { get; private set; }
    public Person CreatedBy { get; set; } = null!;

    public Guid ResponsibleGuid { get; private set; }
    public Person Responsible { get; set; } = null!;

    public int? ParentId { get; private set; }
    public Assignment? Parent { get; set; }

    public int PrimaryDepartmentId { get; private set; }
    public Department PrimaryDepartment { get; set; } = null!;

    public int? CategoryId { get; private set; }
    public Category? Category { get; set; }

    public DateTime DateCreated { get; private set; }

#pragma warning disable CS8618
    public HierarchyId HierarchyPath { get; private set; } = null!;
#pragma warning restore CS8618
    public int Year { get; private set; }

    [MaxLength(256)]
    public string Code { get; private set; } = null!;
    [MaxLength(1000)]
    public string Name { get; private set; } = null!;
    public DateTime DateStarted { get; private set; }
    public DateTime DateOfExpectedCompletion { get; private set; }
    public int PercentFinished { get; private set; }
    public State State { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public Priority Priority { get; private set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;

    public int Level { get; private set; }
    public DateTime? DateClosed { get; private set; }

    public DateTime? DeletedAtUtc { get; private set; }

    public bool IsTransfered { get; private set; }
    public int? TransferedFromId { get; private set; }
    public Assignment? TransferedFrom { get; set; }

    public List<Assignment> Subordinates { get; set; } = [];
    public List<ReservedNumber> UsedReservations { get; set; } = [];
    public List<Person> PinnedBy { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
    public List<Attachment> Attachments { get; set; } = [];
    public List<TaskUserNotification> NotificationSettings { get; set; } = [];

    private readonly List<AssignmentPerson> _assignmentPeople = [];
    public IReadOnlyList<AssignmentPerson> AssignmentPeople => _assignmentPeople;

    private readonly List<AssignmentDepartment> _assignmentDepartments = [];
    public IReadOnlyList<AssignmentDepartment> AssignmentDepartments => _assignmentDepartments;

    private readonly List<Section> _sections = [];
    public IReadOnlyList<Section> Sections => _sections;

    private readonly List<Tag> _tags = [];
    public IReadOnlyList<Tag> Tags => _tags;

    public static Assignment Create(
        Guid createdByGuid,
        string name,
        string description,
        int year,
        int level,
        int? parentId,
        int? categoryId,
        DateTime dateStarted,
        DateTime dateOfExpectedCompletion,
        int percentFinished,
        DateTime dateCreated,
        Priority priority = default,
        Guid? responsibleGuid = null)
        => new()
        {
            PublicId = Guid.NewGuid(),
            CreatedByGuid = createdByGuid,
            ResponsibleGuid = responsibleGuid ?? createdByGuid,
            Name = name,
            Description = description,
            Year = year,
            Level = level,
            ParentId = parentId,
            CategoryId = categoryId,
            DateStarted = dateStarted,
            DateOfExpectedCompletion = dateOfExpectedCompletion,
            PercentFinished = percentFinished,
            DateCreated = dateCreated,
            Priority = priority,
            State = State.Ongoing,
        };

    public void AssignHierarchyPath(HierarchyId path) => HierarchyPath = path;
    public void AssignCode(string code) => Code = code;

    public void SetPrimaryDepartment(int departmentId)
    {
        PrimaryDepartmentId = departmentId;
        AddDepartment(departmentId);
    }

    public void Rename(string name)
    {
        Raise(new AssignmentRenamed(Id, Name, name));
        Name = name;
    }

    public void ChangeDescription(string description)
    {
        Raise(new AssignmentDescriptionChanged(Id, Description, description));
        Description = description;
    }

    public void Reschedule(DateTime dateStarted, DateTime dateOfExpectedCompletion)
    {
        Raise(new AssignmentDatesChanged(Id, DateStarted, dateStarted, DateOfExpectedCompletion, dateOfExpectedCompletion));
        DateStarted = dateStarted;
        DateOfExpectedCompletion = dateOfExpectedCompletion;
    }

    public void ChangeCategory(int? categoryId) => CategoryId = categoryId;

    public void AssignResponsible(Guid responsibleGuid)
    {
        Raise(new AssignmentResponsibleChanged(Id, ResponsibleGuid, responsibleGuid));
        ResponsibleGuid = responsibleGuid;
    }

    public void SetProgress(int percentFinished, bool isSystemGenerated = false)
    {
        Raise(new AssignmentProgressChanged(Id, PercentFinished, percentFinished, isSystemGenerated));
        PercentFinished = percentFinished;
    }

    public void AddParticipant(Guid personGuid, Relationship relationship, Person? person = null)
    {
        var participant = new AssignmentPerson { PersonGuid = personGuid, Relationship = relationship, Assignment = this };
        if (person is not null)
            participant.Person = person;
        _assignmentPeople.Add(participant);
    }

    public void RemoveParticipant(Guid personGuid, Relationship relationship)
        => _assignmentPeople.RemoveAll(p => p.Relationship == relationship && p.PersonGuid == personGuid);

    public void AssignPerson(Guid personGuid, Relationship relationship, string? personName)
    {
        Raise(new PersonAssigned(Id, personGuid, relationship, personName));
        AddParticipant(personGuid, relationship);
    }

    public void UnassignPerson(Guid personGuid, Relationship relationship)
    {
        Raise(new PersonUnassigned(Id, personGuid, relationship, PersonName: null));
        RemoveParticipant(personGuid, relationship);
    }

    public void AddDepartment(int departmentId, Department? department = null)
    {
        if (_assignmentDepartments.Any(u => u.DepartmentId == departmentId))
            return;

        var link = new AssignmentDepartment { DepartmentId = departmentId, Assignment = this };
        if (department is not null)
            link.Department = department;
        _assignmentDepartments.Add(link);
    }

    public void Share(int departmentId, string? departmentName)
    {
        if (_assignmentDepartments.Any(u => u.DepartmentId == departmentId))
            return;
        Raise(new AssignmentShared(Id, departmentId, departmentName));
        AddDepartment(departmentId);
    }

    public void Unshare(int departmentId, string? departmentName)
    {
        if (departmentId == PrimaryDepartmentId)
            throw new CannotUnsharePrimaryDepartmentException(Id, departmentId);
        if (_assignmentDepartments.All(u => u.DepartmentId != departmentId))
            return;
        Raise(new AssignmentUnshared(Id, departmentId, departmentName));
        _assignmentDepartments.RemoveAll(u => u.DepartmentId == departmentId);
    }

    public void AddSection(Section section) => _sections.Add(section);
    public void RemoveSection(Section section) => _sections.Remove(section);

    public void SetTags(IEnumerable<Tag> tags)
    {
        _tags.Clear();
        _tags.AddRange(tags);
    }

    public void ChangeState(State state, DateTime? dateClosed)
    {
        State = state;
        DateClosed = dateClosed;
    }

    public void SubmitForReview()
    {
        Raise(new AssignmentSubmittedForReview(Id));
        State = State.InReview;
    }

    public void Approve(DateTime completedAtUtc)
    {
        Raise(new AssignmentStateChanged(Id, State, State.Completed, IsSystemGenerated: false));
        State = State.Completed;
        DateClosed = completedAtUtc;
    }

    public void Reject()
    {
        Raise(new AssignmentReviewRejected(Id));
        State = State.Ongoing;
        DateClosed = null;
    }

    public void MarkTransferred() => IsTransfered = true;
    public void SetTransferredFrom(int assignmentId) => TransferedFromId = assignmentId;

    public void SoftDelete(DateTime whenUtc) => DeletedAtUtc ??= whenUtc;

    public void Restore() => DeletedAtUtc = null;

    private readonly List<IDomainEvent> _domainEvents = [];

    [NotMapped]
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents;

    public void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();

    public Guid? LastModifiedByGuid { get; set; }
    public DateTime LastModifiedAtUtc { get; set; }
}
