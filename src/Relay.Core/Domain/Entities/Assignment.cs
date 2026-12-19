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

    /// <summary>The position holder of a top-level assignment: the function, not a person, so the right
    /// to approve follows whoever holds the function now. Always null below the top level.</summary>
    public int? PositionId { get; private set; }
    public Position? Position { get; set; }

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

    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;

    public int Level { get; private set; }
    public DateTime? DateClosed { get; private set; }

    public DateTime? DeletedAtUtc { get; private set; }

    /// <summary>
    /// Set while the assignment is canceled only because its ancestor was: which ancestor,
    /// and the state reopening that ancestor restores. Null for anything canceled on its own.
    /// </summary>
    public int? CanceledByAncestorId { get; private set; }
    public State? StateBeforeAncestorCancel { get; private set; }

    public DateTime? LockedAtUtc { get; private set; }
    public Guid? LockedByGuid { get; private set; }

    /// <summary>
    /// Convenience for domain and mapping code. Query predicates must test
    /// <see cref="LockedAtUtc"/> directly - this is not mapped, so EF cannot translate it.
    /// </summary>
    [NotMapped]
    public bool IsLocked => LockedAtUtc is not null;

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
            State = State.Ongoing,
        };

    /// <summary>Places the assignment in the tree. <see cref="Level"/> follows from the path (0 for a
    /// top-level assignment), so no caller can set a level that disagrees with where it sits.</summary>
    public void AssignHierarchyPath(HierarchyId path)
    {
        HierarchyPath = path;
        Level = path.GetLevel() - 1;
    }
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

    public void SetPosition(int? positionId)
    {
        if (positionId is not null && ParentId is not null)
            throw new InvalidOperationException("Only a top-level assignment has a position.");
        if (Position?.Id != positionId)
            Position = null;
        PositionId = positionId;
    }

    public void AssignResponsible(Guid responsibleGuid, string? oldName = null, string? newName = null)
    {
        Raise(new AssignmentResponsibleChanged(Id, ResponsibleGuid, responsibleGuid, oldName, newName));
        ResponsibleGuid = responsibleGuid;
    }

    public void SetProgress(int percentFinished, bool isSystemGenerated = false)
    {
        Raise(new AssignmentProgressChanged(Id, PercentFinished, percentFinished, isSystemGenerated));
        PercentFinished = percentFinished;
    }

    public void AddParticipant(Guid personGuid, Relationship relationship, Person? person = null)
    {
        // One person counts once per role (DATA-06).
        if (_assignmentPeople.Any(p => p.PersonGuid == personGuid && p.Relationship == relationship))
            return;

        var participant = new AssignmentPerson { PersonGuid = personGuid, Relationship = relationship, Assignment = this };
        if (person is not null)
            participant.Person = person;
        _assignmentPeople.Add(participant);
    }

    public void RemoveParticipant(Guid personGuid, Relationship relationship)
        => _assignmentPeople.RemoveAll(p => p.Relationship == relationship && p.PersonGuid == personGuid);

    /// <param name="byMention">The text mentioned them: they hear of it by the Mention.</param>
    public void AssignPerson(Guid personGuid, Relationship relationship, string? personName, bool byMention = false)
    {
        if (_assignmentPeople.Any(p => p.PersonGuid == personGuid && p.Relationship == relationship))
            return;

        Raise(new PersonAssigned(Id, personGuid, relationship, personName, byMention));
        AddParticipant(personGuid, relationship);
    }

    public void UnassignPerson(Guid personGuid, Relationship relationship, string? personName = null)
    {
        Raise(new PersonUnassigned(Id, personGuid, relationship, personName));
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

    /// <summary>
    /// A state change a person made in the edit: recorded here and, for a sub-task, on its parent.
    /// Completed and Canceled close it at <paramref name="nowUtc"/>; anything else reopens it.
    /// </summary>
    public void TransitionTo(State newState, DateTime nowUtc)
    {
        if (State == newState)
            return;
        // Canceled with its ancestor: it comes back when the ancestor does, not on its own.
        if (CanceledByAncestorId is not null)
            throw new AncestorCanceledException(Id);

        Raise(new AssignmentStateChanged(Id, State, newState, IsSystemGenerated: false));
        RaiseOnParent(State, newState);
        ChangeState(newState, newState is State.Completed or State.Canceled ? nowUtc : null);
    }

    /// <summary>
    /// The cascade: an open (Ongoing, In review) descendant of <paramref name="ancestor"/>
    /// is canceled with it, remembering its state. Anything already closed is left alone.
    /// </summary>
    public void CancelWithAncestor(Assignment ancestor, DateTime nowUtc)
    {
        if (State is not (State.Ongoing or State.InReview))
            return;

        Raise(new AssignmentCanceledByAncestor(Id, State, ancestor.Id, ancestor.Code, ancestor.Name));
        RaiseOnParent(State, State.Canceled);
        StateBeforeAncestorCancel = State;
        CanceledByAncestorId = ancestor.Id;
        ChangeState(State.Canceled, nowUtc);
    }

    /// <summary>Reopening <paramref name="ancestor"/> restores what its cancel canceled, and only that.</summary>
    public void RestoreWithAncestor(Assignment ancestor)
    {
        if (CanceledByAncestorId != ancestor.Id || State != State.Canceled)
            return;

        var restored = StateBeforeAncestorCancel ?? State.Ongoing;
        Raise(new AssignmentRestoredWithAncestor(Id, restored, ancestor.Id, ancestor.Code, ancestor.Name));
        RaiseOnParent(State, restored);
        CanceledByAncestorId = null;
        StateBeforeAncestorCancel = null;
        ChangeState(restored, null);
    }

    public void Approve(DateTime completedAtUtc)
    {
        Raise(new AssignmentStateChanged(Id, State, State.Completed, IsSystemGenerated: false));
        RaiseOnParent(State, State.Completed);
        State = State.Completed;
        DateClosed = completedAtUtc;
    }

    public void Reject()
    {
        Raise(new AssignmentReviewRejected(Id));
        State = State.Ongoing;
        DateClosed = null;
    }

    /// <summary>
    /// The parent's record of a sub-task being completed, canceled or reopened. Sending
    /// for review or returning it is the child's own business, not the parent's.
    /// </summary>
    private void RaiseOnParent(State oldState, State newState)
    {
        if (ParentId is not int parentId)
            return;

        AssignmentChangeEvent? e = newState switch
        {
            State.Completed => new SubAssignmentCompleted(parentId, Code, Name),
            State.Canceled => new SubAssignmentCanceled(parentId, Code, Name),
            State.Ongoing or State.InReview when oldState is State.Completed or State.Canceled
                => new SubAssignmentReopened(parentId, Code, Name),
            _ => null,
        };
        if (e is not null)
            Raise(e);
    }

    public void MarkTransferred() => IsTransfered = true;
    public void SetTransferredFrom(int assignmentId) => TransferedFromId = assignmentId;

    public void SoftDelete(DateTime whenUtc) => DeletedAtUtc ??= whenUtc;

    public void Restore() => DeletedAtUtc = null;

    /// <summary>
    /// Walls this assignment and its whole subtree off from everyone who is not involved in it,
    /// involved in an ancestor, a department admin, or a super-admin. Idempotent.
    /// </summary>
    public void Lock(Guid byGuid, DateTime whenUtc)
    {
        if (LockedAtUtc is not null)
            return;

        Raise(new AssignmentLocked(Id, byGuid, whenUtc));
        LockedAtUtc = whenUtc;
        LockedByGuid = byGuid;
    }

    /// <summary>Returns the subtree to the open department-wide default. Idempotent.</summary>
    public void Unlock(Guid byGuid, DateTime whenUtc)
    {
        if (LockedAtUtc is null)
            return;

        Raise(new AssignmentUnlocked(Id, byGuid, whenUtc, LockedAtUtc.Value));
        LockedAtUtc = null;
        LockedByGuid = null;
    }

    private readonly List<IDomainEvent> _domainEvents = [];

    [NotMapped]
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents;

    public void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();

    public Guid? LastModifiedByGuid { get; set; }
    public DateTime LastModifiedAtUtc { get; set; }
}
