using Relay.Core.Common.Calendar;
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
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;

namespace Relay.Unit.Notifications;

/// <summary>A clock stopped at one instant.</summary>
internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>The deadline reminder job.</summary>
public sealed class DeadlineReminderTests
{
    private static readonly Guid Owner = Guid.NewGuid();      // Responsible and Solver: one notice
    private static readonly Guid Cow = Guid.NewGuid();        // Coworker
    private static readonly Guid Inf = Guid.NewGuid();        // Informed: none
    private static readonly Guid Muted = Guid.NewGuid();      // Solver with every switch off: still reminded

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IBackgroundJobClient _jobs = Substitute.For<IBackgroundJobClient>();
    private readonly List<(NotificationType Type, Guid User, string Message)> _inApp = [];

    public DeadlineReminderTests()
    {
        _uow.AssignmentRepository.GetAssignmentsDueBetweenAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>()).Returns([]);
        _uow.NotificationRepository.TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>())
            .Returns(ci =>
            {
                var added = ci.Arg<IReadOnlyCollection<Notification>>();
                _inApp.AddRange(added.Select(n => (n.Type, n.UserId, n.Message)));
                return added.Select(n => n.UserId).ToList();
            });
    }

    private static Assignment Task(int id, DateTime deadline)
    {
        var a = Assignment.Create(Guid.NewGuid(), $"Task {id}", "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), deadline, 0, DateTime.UtcNow, responsibleGuid: Owner);
        typeof(Assignment).GetProperty(nameof(Assignment.Id))!.SetValue(a, id);
        a.AssignCode($"1000 26 00{id}");
        a.AssignHierarchyPath(HierarchyId.Parse($"/{id}/"));
        a.AddParticipant(Owner, Relationship.Solver, new Person { GUID = Owner });
        a.AddParticipant(Cow, Relationship.Coworker, new Person { GUID = Cow });
        a.AddParticipant(Inf, Relationship.Informed, new Person { GUID = Inf });
        a.AddParticipant(Muted, Relationship.Solver, new Person { GUID = Muted });
        a.NotificationSettings.Add(new TaskUserNotification { UserId = Muted, Settings = NotificationSettingFlags.None });
        return a;
    }

    private EmailNotificationService Service(DateTimeOffset utcNow)
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(ci => new DirectoryPerson { Guid = ci.Arg<Guid>().ToString(), Email = $"{ci.Arg<Guid>()}@example.com" });
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(ci => new PersonDto { Guid = ci.Arg<DirectoryPerson>().Guid, Email = ci.Arg<DirectoryPerson>().Email });
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Application:DaysBeforeDueDateNotification:0"] = "1",
                ["Application:DaysBeforeDueDateNotification:1"] = "3",
            })
            .Build();

        return new EmailNotificationService(_uow, directory, mapper, Substitute.For<IEmailService>(), _jobs,
            Substitute.For<ICurrentDispatchContext>(), config, NullLogger<EmailNotificationService>.Instance,
            Options.Create(new EmailNotificationOptions()), Substitute.For<INotificationSwitchesStore>(), new FixedClock(utcNow),
            new WorkingCalendar(new CalendarOptions { TimeZone = "Europe/Prague", Holidays = HolidaySets.Czech }));
    }

    private List<(string Subject, string Body, List<string> To)> Mails() => _jobs.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
        .Select(c => (Job)c.GetArguments()[0]!)
        .Where(j => j.Method.Name == nameof(IEmailService.SendEmailAsync))
        .Select(j => ((string)j.Args[0], System.Net.WebUtility.HtmlDecode((string)j.Args[1]), ((IEnumerable<string>)j.Args[2]).Order().ToList()))
        .ToList();

    private static readonly DateTimeOffset FridayMorning = new(2026, 12, 4, 5, 0, 0, TimeSpan.Zero); // 06:00 Prague
    private static DateOnly D(int m, int d) => new(2026, m, d);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task At_six_in_Prague_on_friday_4_december_it_asks_for_fridays_three_ranges()
    {
        await Service(FridayMorning).NotifyAssignmentsDueAsync(Ct);

        await _uow.AssignmentRepository.Received(1).GetAssignmentsDueBetweenAsync(D(12, 4), D(12, 7)); // 1 working day
        await _uow.AssignmentRepository.Received(1).GetAssignmentsDueBetweenAsync(D(12, 8), D(12, 9)); // 3 working days
        await _uow.AssignmentRepository.Received(1).GetAssignmentsDueBetweenAsync(D(12, 2), D(12, 3)); // overdue
    }

    [Fact]
    public async Task Half_past_midnight_in_Prague_is_already_saturday_and_sends_nothing()
    {
        await Service(new DateTimeOffset(2026, 12, 4, 23, 30, 0, TimeSpan.Zero)).NotifyAssignmentsDueAsync(Ct);

        await _uow.AssignmentRepository.DidNotReceive().GetAssignmentsDueBetweenAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>());
        Mails().ShouldBeEmpty();
    }

    [Fact]
    public async Task The_reminder_goes_to_solver_coworker_and_responsible_once_each_with_working_days_left()
    {
        _uow.AssignmentRepository.GetAssignmentsDueBetweenAsync(D(12, 4), D(12, 7)).Returns([Task(1, new DateTime(2026, 12, 7))]);

        await Service(FridayMorning).NotifyAssignmentsDueAsync(Ct);

        _inApp.Where(n => n.Type == NotificationType.AssignmentDue).Select(n => n.User).Order()
            .ShouldBe(new[] { Owner, Cow, Muted }.Order());
        var mail = Mails().ShouldHaveSingleItem();
        mail.Subject.ShouldBe("Relay task 1000 26 001 - Deadline approaching");
        mail.Body.ShouldContain("1 working day left");
        mail.To.ShouldBe(new[] { Owner, Cow, Muted }.Select(g => $"{g}@example.com").Order().ToList());
        _inApp.ShouldAllBe(n => n.Message == mail.Subject);
    }

    [Fact]
    public async Task A_deadline_tomorrow_says_tomorrow()
    {
        _uow.AssignmentRepository.GetAssignmentsDueBetweenAsync(D(12, 2), D(12, 3)).Returns([Task(2, new DateTime(2026, 12, 3))]);

        await Service(new DateTimeOffset(2026, 12, 2, 5, 0, 0, TimeSpan.Zero)).NotifyAssignmentsDueAsync(Ct);

        Mails().ShouldHaveSingleItem().Body.ShouldContain("Task due tomorrow");
    }

    [Fact]
    public async Task The_overdue_reminder_has_its_own_kind_and_subject()
    {
        _uow.AssignmentRepository.GetAssignmentsDueBetweenAsync(D(12, 2), D(12, 3)).Returns([Task(3, new DateTime(2026, 12, 3))]);

        await Service(FridayMorning).NotifyAssignmentsDueAsync(Ct);

        _inApp.Select(n => n.Type).Distinct().ShouldBe([NotificationType.AssignmentOverdue]);
        var mail = Mails().ShouldHaveSingleItem();
        mail.Subject.ShouldBe("Relay task 1000 26 003 - Deadline passed");
        mail.Body.ShouldContain("Deadline passed for task");
        mail.To.ShouldNotContain($"{Inf}@example.com");
    }

    [Theory]
    [InlineData(1, "1 working day left")]
    [InlineData(3, "3 working days left")]
    [InlineData(5, "5 working days left")]
    public void Remaining_working_days(int n, string text)
        => EmailNotificationService.RemainingWorkingDays(n).ShouldBe(text);
}
