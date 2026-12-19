using Hangfire;
using Hangfire.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Common.Jobs;
using Relay.Core.Contracts.Email;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Notifications;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;

namespace Relay.Unit.Notifications;

/// <summary>
/// Who gets which notice after the notification audit 2026-12: no duplicates and no notice of your own action
///, the Responsible on Completion, Comments and Attachments, per-task switches for mail and in-app alike
///, own bell kinds and completion under "Task changes".
/// </summary>
public sealed class NoticeRecipientsTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();      // Responsible, on no role
    private static readonly Guid Sol = Guid.NewGuid();        // Solver
    private static readonly Guid Cow = Guid.NewGuid();        // Coworker
    private static readonly Guid Inf = Guid.NewGuid();        // Informed
    private static readonly Guid Muted = Guid.NewGuid();      // Solver who switched everything off for the task
    private static readonly Guid ParentOwner = Guid.NewGuid();
    private const int ParentId = 6, Id = 7;

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IBackgroundJobClient _jobs = Substitute.For<IBackgroundJobClient>();
    private readonly List<(NotificationType Type, Guid User, int? AssignmentId)> _inApp = [];
    private readonly Assignment _task;
    private readonly Assignment _parent;

    public NoticeRecipientsTests()
    {
        _parent = Seed(ParentId, ParentOwner, "/1/", "1000 26 001", parentId: null);
        _task = Seed(Id, Owner, "/1/1/", "1000 26 001 001", parentId: ParentId);
        _task.AddParticipant(Sol, Relationship.Solver, new Person { GUID = Sol });
        _task.AddParticipant(Cow, Relationship.Coworker, new Person { GUID = Cow });
        _task.AddParticipant(Inf, Relationship.Informed, new Person { GUID = Inf });
        _task.AddParticipant(Muted, Relationship.Solver, new Person { GUID = Muted });
        _task.AddParticipant(Actor, Relationship.Solver, new Person { GUID = Actor });
        _task.NotificationSettings.Add(new TaskUserNotification { UserId = Muted, Settings = NotificationSettingFlags.None });

        _uow.NotificationRepository.TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>())
            .Returns(ci =>
            {
                var added = ci.Arg<IReadOnlyCollection<Notification>>();
                _inApp.AddRange(added.Select(n => (n.Type, n.UserId, n.AssignmentId)));
                return added.Select(n => n.UserId).ToList();
            });
        _uow.PeopleRepository.GetByGuidsAsync(Arg.Any<IEnumerable<Guid>>()).Returns(new Dictionary<Guid, Person>());
    }

    private Assignment Seed(int id, Guid owner, string path, string code, int? parentId)
    {
        var a = Assignment.Create(Actor, "Task", "", 2026, path.Count(c => c == '/') - 1, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: owner);
        typeof(Assignment).GetProperty(nameof(Assignment.Id))!.SetValue(a, id);
        a.AssignCode(code);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        _uow.AssignmentRepository.GetByIdWithIncludesAsync(id).Returns(a);
        _uow.AssignmentRepository.GetByIdAsync(id).Returns(a);
        return a;
    }

    private EmailNotificationService Service()
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(ci => new DirectoryPerson
            { Guid = ci.Arg<Guid>().ToString(), DisplayName = "Someone", Email = $"{ci.Arg<Guid>()}@example.com" });
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(ci => new PersonDto { Guid = ci.Arg<DirectoryPerson>().Guid, DisplayName = "Someone", Email = ci.Arg<DirectoryPerson>().Email });

        return new EmailNotificationService(_uow, directory, mapper, Substitute.For<IEmailService>(), _jobs,
            Substitute.For<ICurrentDispatchContext>(), new ConfigurationBuilder().Build(),
            NullLogger<EmailNotificationService>.Instance, Options.Create(new EmailNotificationOptions()),
            Substitute.For<INotificationSwitchesStore>());
    }

    private List<Guid> InApp(NotificationType type, int id = Id)
        => _inApp.Where(n => n.Type == type && n.AssignmentId == id).Select(n => n.User).Order().ToList();

    /// <summary>Recipients of every mail whose subject ends with <paramref name="what"/>.</summary>
    private List<string> MailTo(string what) => _jobs.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
        .Select(c => (Job)c.GetArguments()[0]!)
        .Where(j => j.Method.Name == nameof(IEmailService.SendEmailAsync) && ((string)j.Args[0]).EndsWith(what))
        .SelectMany(j => (IEnumerable<string>)j.Args[2])
        .Order()
        .ToList();

    private static List<Guid> Set(params Guid[] people) => people.Order().ToList();
    private static List<string> Mails(params Guid[] people) => people.Select(g => $"{g}@example.com").Order().ToList();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static AssignmentEditedNotification Edit(
        bool completed = false, IReadOnlyList<PersonRelationChange>? added = null, IReadOnlyList<AuditFieldChange>? changes = null)
        => new(Id, Actor, DateTime.UtcNow, completed, added ?? [], [], [], changes ?? []);

    private static AuditFieldChange State(State from, State to)
        => new() { Field = AuditFieldKeys.State, From = from.ToString(), To = to.ToString() };

    [Fact]
    public async Task A_change_goes_to_everyone_on_the_task_and_its_responsible_except_the_actor_and_the_muted()
    {
        await Service().NotifyAsync(Edit(changes: [new() { Field = AuditFieldKeys.Name, From = "A", To = "B" }]), Ct);

        InApp(NotificationType.AssignmentEdited).ShouldBe(Set(Owner, Sol, Cow, Inf));
        MailTo("Changed").ShouldBe(Mails(Owner, Sol, Cow, Inf));
    }

    [Fact]
    public async Task Someone_added_gets_only_added_to_task_the_others_the_change()
    {
        var newcomer = Guid.NewGuid();
        _task.AddParticipant(newcomer, Relationship.Informed, new Person { GUID = newcomer });

        await Service().NotifyAsync(Edit(
            added: [new PersonRelationChange(newcomer, Relationship.Informed)],
            changes: [new() { Field = "Informed", To = newcomer.ToString(), ToLabel = "New" }]), Ct);

        InApp(NotificationType.AssignmentEdited).ShouldNotContain(newcomer);
        InApp(NotificationType.AssignmentEdited).ShouldContain(Sol);
        InApp(NotificationType.PersonAdded).ShouldBe([newcomer]);
        MailTo("Changed").ShouldNotContain($"{newcomer}@example.com");
    }

    [Fact]
    public async Task Adding_or_removing_yourself_sends_you_nothing()
    {
        await Service().NotifyAsync(new AssignmentEditedNotification(Id, Actor, DateTime.UtcNow, false,
            [new PersonRelationChange(Actor, Relationship.Informed)], [new PersonRelationChange(Actor, Relationship.Solver)], [], []), Ct);

        InApp(NotificationType.PersonAdded).ShouldBeEmpty();
        InApp(NotificationType.PersonRemoved).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_completion_sends_only_task_completed_to_the_task_and_its_responsible_never_to_whoever_completed_it()
    {
        await Service().NotifyAsync(Edit(completed: true, changes: [State(Relay.Core.Domain.Enums.State.InReview, Relay.Core.Domain.Enums.State.Completed)]), Ct);

        InApp(NotificationType.AssignmentEdited).ShouldBeEmpty();
        MailTo("Changed").ShouldBeEmpty();
        InApp(NotificationType.AssignmentCompleted).ShouldBe(Set(Owner, Sol, Cow, Inf));
        MailTo("Task completed").ShouldBe(Mails(Owner, Sol, Cow, Inf));
    }

    [Fact]
    public async Task A_completion_with_another_change_still_sends_a_change_for_that_change_alone()
    {
        await Service().NotifyAsync(Edit(completed: true, changes:
        [
            State(Relay.Core.Domain.Enums.State.Ongoing, Relay.Core.Domain.Enums.State.Completed),
            new() { Field = AuditFieldKeys.Name, From = "A", To = "B" },
        ]), Ct);

        InApp(NotificationType.AssignmentEdited).ShouldBe(Set(Owner, Sol, Cow, Inf));
        InApp(NotificationType.AssignmentCompleted).ShouldBe(Set(Owner, Sol, Cow, Inf));
    }

    [Fact]
    public async Task The_parents_people_and_its_responsible_get_sub_task_completed()
    {
        var parentSolver = Guid.NewGuid();
        _parent.AddParticipant(parentSolver, Relationship.Solver, new Person { GUID = parentSolver });

        await Service().NotifyAsync(Edit(completed: true), Ct);

        InApp(NotificationType.AssignmentCompleted, ParentId).ShouldBe(Set(ParentOwner, parentSolver));
        MailTo("Sub-task completed").ShouldBe(Mails(ParentOwner, parentSolver));
    }

    [Fact]
    public async Task The_creator_gets_no_creation_notice_the_responsible_does()
    {
        await Service().NotifyAssignmentCreatedAsync(Id, Ct);

        InApp(NotificationType.AssignmentCreated).ShouldBe(Set(Owner, Sol, Cow, Inf, Muted));
        MailTo("Sub-task created").ShouldNotContain($"{Actor}@example.com");
    }

    [Fact]
    public async Task A_comment_reaches_the_responsible_unless_they_switched_comments_off()
    {
        _uow.CommentsRepository.GetByIdWithAssignmentAsync(3)
            .Returns(new Comment { Id = 3, AssignmentId = Id, Assignment = _task, AuthorGuid = Actor, Text = "<p>x</p>" });

        await Service().NotifyCommentAddedAsync(3, Ct);
        InApp(NotificationType.CommentAdded).ShouldBe(Set(Owner, Sol, Cow, Inf));

        _inApp.Clear();
        _task.NotificationSettings.Add(new TaskUserNotification { UserId = Owner, Settings = NotificationSettingFlags.OnTaskChange });
        await Service().NotifyCommentAddedAsync(3, Ct);
        InApp(NotificationType.CommentAdded).ShouldBe(Set(Sol, Cow, Inf));
    }

    [Fact]
    public async Task An_attachment_reaches_the_responsible_not_its_author()
    {
        _uow.AttachmentsRepository.GetByAssignmentAndNameAsync(Id, "a.pdf", Arg.Any<CancellationToken>())
            .Returns(new Attachment { Id = 1, AssignmentId = Id, AuthorGuid = Actor, Name = "a.pdf", ContentType = "application/pdf", FilePath = "x" });

        await Service().NotifyAttachmentAddedAsync(Id, "a.pdf", Ct);

        InApp(NotificationType.AttachmentAdded).ShouldBe(Set(Owner, Sol, Cow, Inf));
        MailTo("New attachment").ShouldBe(Mails(Owner, Sol, Cow, Inf));
    }

    [Fact]
    public async Task Whoever_sends_it_for_review_gets_no_mail_of_it()
    {
        _uow.AssignmentRepository.GetReviewApproversAsync(Id).Returns(new ReviewApprovers(Owner, Actor));

        await Service().NotifyReviewSubmittedAsync(Id, Sol, cancellationToken: Ct);

        InApp(NotificationType.AssignmentInReview).ShouldBe(Set(Actor, Owner));
        MailTo("Submitted for review").ShouldBe(Mails(Actor, Owner));
    }

    [Fact]
    public async Task Sent_back_for_rework_has_its_own_bell_kind()
    {
        await Service().NotifyReviewRejectedAsync(Id, Owner, cancellationToken: Ct);

        InApp(NotificationType.ReviewRejected).ShouldBe(Set(Sol, Muted, Actor));
        InApp(NotificationType.AssignmentEdited).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_cascade_has_its_own_bell_kinds()
    {
        _uow.AssignmentRepository.GetForNotificationAsync(Arg.Any<IReadOnlyList<int>>()).Returns([_task]);
        _uow.AssignmentRepository.IsVisibleToPersonAsync(Arg.Any<int>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);

        await Service().NotifyCascadeAsync(new AssignmentCascadeNotification(ParentId, ParentOwner, Canceled: true, [Id]), Ct);

        InApp(NotificationType.AncestorCanceled).ShouldBe(Set(Owner, Sol, Cow, Inf, Actor));
    }
}
