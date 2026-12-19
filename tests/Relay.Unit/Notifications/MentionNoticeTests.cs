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
using Relay.Core.Features.Mentions;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;

namespace Relay.Unit.Notifications;

/// <summary>
/// The "Mention": a short notice to each mentioned person who may open the task
///, regular notices unchanged, one notice for someone the mention added, and the switches.
/// </summary>
public sealed class MentionNoticeTests
{
    private static readonly Guid Author = Guid.NewGuid();
    private static readonly Guid Avery = Guid.NewGuid();   // on the task, Informed
    private static readonly Guid Sol = Guid.NewGuid();    // on the task, Solver
    private static readonly Guid Pat = Guid.NewGuid();   // added by the mention
    private static readonly Guid Jordan = Guid.NewGuid();    // may not open the task
    private static readonly Guid Otis = Guid.NewGuid();    // turned the Mention off in Profile
    private const int Id = 7;

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IBackgroundJobClient _jobs = Substitute.For<IBackgroundJobClient>();
    private readonly INotificationSwitchesStore _switches = Substitute.For<INotificationSwitchesStore>();
    private readonly List<(NotificationType Type, Guid User)> _inApp = [];
    private readonly Assignment _assignment;

    public MentionNoticeTests()
    {
        _assignment = Assignment.Create(Author, "Budget", "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: Author);
        typeof(Assignment).GetProperty(nameof(Assignment.Id))!.SetValue(_assignment, Id);
        _assignment.AssignCode("1000 26 001");
        _assignment.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        _assignment.AddParticipant(Sol, Relationship.Solver, new Person { GUID = Sol });
        _assignment.AddParticipant(Avery, Relationship.Informed, new Person { GUID = Avery });
        _assignment.AddParticipant(Pat, Relationship.Informed, new Person { GUID = Pat });

        _uow.AssignmentRepository.GetByIdAsync(Id).Returns(_assignment);
        _uow.AssignmentRepository.GetByIdWithIncludesAsync(Id).Returns(_assignment);
        _uow.AssignmentRepository.IsVisibleToPersonAsync(Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => ci.ArgAt<Guid>(1) != Jordan);
        _uow.PeopleRepository.GetByGuidsAsync(Arg.Any<IEnumerable<Guid>>())
            .Returns(ci => ci.Arg<IEnumerable<Guid>>().ToDictionary(g => g, g => new Person { GUID = g, MentionNoticesOff = g == Otis }));
        _uow.NotificationRepository.TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>())
            .Returns(ci =>
            {
                var added = ci.Arg<IReadOnlyCollection<Notification>>();
                _inApp.AddRange(added.Select(n => (n.Type, n.UserId)));
                return added.Select(n => n.UserId).ToList();
            });
        _switches.MentionNotices.Returns(true);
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
            NullLogger<EmailNotificationService>.Instance, Options.Create(new EmailNotificationOptions()), _switches);
    }

    private static string MailOf(Guid g) => $"{g}@example.com";

    /// <summary>Every mail enqueued: its subject, body and recipients.</summary>
    private List<(string Subject, string Html, List<string> To)> Mails() => _jobs.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
        .Select(c => (Job)c.GetArguments()[0]!)
        .Where(j => j.Method.Name == nameof(IEmailService.SendEmailAsync))
        .Select(j => ((string)j.Args[0], (string)j.Args[1], ((IEnumerable<string>)j.Args[2]).ToList()))
        .ToList();

    private List<Guid> InApp(NotificationType type) => _inApp.Where(n => n.Type == type).Select(n => n.User).ToList();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_mentioned_person_gets_one_short_mention_never_the_author_or_someone_who_cannot_open_it()
    {
        await Service().NotifyMentionedAsync(Id, [Author, Avery, Jordan], [], Author, MentionSource.Comment, Ct);

        InApp(NotificationType.Mentioned).ShouldBe([Avery]);
        var mail = Mails().ShouldHaveSingleItem();
        mail.Subject.ShouldBe("Relay task 1000 26 001 - Mention");
        mail.To.ShouldBe([MailOf(Avery)]);
        mail.Html.ShouldContain("in a comment");
        mail.Html.ShouldNotContain("added you");
    }

    [Fact]
    public async Task Someone_the_mention_added_reads_that_they_were_added()
    {
        await Service().NotifyMentionedAsync(Id, [Avery, Pat], [Pat], Author, MentionSource.Description, Ct);

        InApp(NotificationType.Mentioned).OrderBy(g => g).ShouldBe(new[] { Avery, Pat }.OrderBy(g => g));
        var mails = Mails();
        mails.Count.ShouldBe(2);
        mails.Single(m => m.To.Contains(MailOf(Pat))).Html.ShouldContain("added you as Informed");
        mails.Single(m => m.To.Contains(MailOf(Avery))).Html.ShouldNotContain("added you");
        mails.ShouldAllBe(m => m.Html.Contains("in the task description"));
    }

    [Fact]
    public async Task With_the_super_admin_switch_off_nobody_gets_a_mention()
    {
        _switches.MentionNotices.Returns(false);

        await Service().NotifyMentionedAsync(Id, [Avery], [], Author, MentionSource.Comment, Ct);

        _inApp.ShouldBeEmpty();
        Mails().ShouldBeEmpty();
    }

    [Fact]
    public async Task Someone_who_turned_it_off_in_profil_gets_nothing()
    {
        await Service().NotifyMentionedAsync(Id, [Otis], [], Author, MentionSource.Comment, Ct);

        _inApp.ShouldBeEmpty();
        Mails().ShouldBeEmpty();
    }

    private void SeedComment()
    {
        var comment = new Comment { Id = 3, AssignmentId = Id, Assignment = _assignment, AuthorGuid = Author, Text = "<p>x</p>" };
        _uow.CommentsRepository.GetByIdWithAssignmentAsync(3).Returns(comment);
    }

    [Fact]
    public async Task A_comment_still_tells_participants_but_not_someone_it_added_by_mention()
    {
        SeedComment();

        await Service().NotifyCommentAddedAsync(3, [Pat], Ct);

        var to = InApp(NotificationType.CommentAdded);
        to.ShouldContain(Avery);
        to.ShouldContain(Sol);
        to.ShouldNotContain(Pat);
    }

    [Fact]
    public async Task With_the_mention_off_someone_added_by_a_comment_gets_the_regular_notice()
    {
        _switches.MentionNotices.Returns(false);
        SeedComment();

        await Service().NotifyCommentAddedAsync(3, [Pat], Ct);

        InApp(NotificationType.CommentAdded).ShouldContain(Pat);
    }

    private static AssignmentEditedNotification Added(Guid who, bool byMention) => new(
        Id, Author, DateTime.UtcNow, false, [new PersonRelationChange(who, Relationship.Informed)], [], ["PersonAssigned"],
        AddedByMention: byMention ? [who] : null);

    [Fact]
    public async Task Someone_added_by_a_mention_gets_no_separate_assignment_notice()
    {
        await Service().NotifyAsync(Added(Pat, byMention: true), Ct);

        InApp(NotificationType.PersonAdded).ShouldNotContain(Pat);
    }

    [Fact]
    public async Task With_the_mention_off_someone_added_by_a_mention_gets_the_assignment_notice()
    {
        _switches.MentionNotices.Returns(false);

        await Service().NotifyAsync(Added(Pat, byMention: true), Ct);

        InApp(NotificationType.PersonAdded).ShouldContain(Pat);
    }

    [Fact]
    public async Task Someone_added_through_osoby_still_gets_the_assignment_notice()
    {
        await Service().NotifyAsync(Added(Pat, byMention: false), Ct);

        InApp(NotificationType.PersonAdded).ShouldContain(Pat);
    }

    [Fact]
    public async Task On_create_a_mentioned_informed_gets_the_mention_instead_and_a_mentioned_solver_gets_both()
    {
        var mention = (Guid g) => $"<span data-ref=\"person\" data-id=\"{g}\">@X</span>";
        _assignment.ChangeDescription($"<p>{mention(Avery)} {mention(Sol)}</p>");

        await Service().NotifyAssignmentCreatedAsync(Id, Ct);

        var created = InApp(NotificationType.AssignmentCreated);
        created.ShouldContain(Sol);
        created.ShouldNotContain(Avery);
        created.ShouldContain(Pat);
        InApp(NotificationType.Mentioned).OrderBy(g => g).ShouldBe(new[] { Avery, Sol }.OrderBy(g => g));
        Mails().Single(m => m.Subject.EndsWith("Mention") && m.To.Contains(MailOf(Avery))).Html.ShouldContain("added you as Informed");
    }
}
