using System.Reflection;
using Hangfire;
using Hangfire.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Common.Jobs;
using Relay.Core.Contracts.Email;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Infra.Persistence;

namespace Relay.Unit.Jobs;

/// <summary>DATA-02: the outbox and due-date jobs do not overlap, do not retry, and a duplicate dispatch sends no second mail.</summary>
public sealed class NotificationJobSafetyTests
{
    private static IEnumerable<JobFilter> FiltersOf(Job job) => new JobFilterAttributeFilterProvider().GetFilters(job);

    [Fact]
    public void The_outbox_job_has_no_overlap_and_no_retry()
    {
        var job = Job.FromExpression<OutboxProcessor>(p => p.ProcessPendingAsync(CancellationToken.None));

        var filters = FiltersOf(job).Select(f => f.Instance).ToList();

        filters.OfType<DisableConcurrentExecutionAttribute>().ShouldHaveSingleItem();
        filters.OfType<AutomaticRetryAttribute>().ShouldHaveSingleItem().Attempts.ShouldBe(0);
    }

    [Fact]
    public void The_due_date_job_as_registered_on_the_interface_has_no_overlap_and_no_retry()
    {
        // Program.cs registers it exactly like this; Hangfire reads the filters from the interface method.
        var job = Job.FromExpression<IEmailNotificationService>(s => s.NotifyAssignmentsDueAsync(CancellationToken.None));

        var filters = FiltersOf(job).Select(f => f.Instance).ToList();

        filters.OfType<DisableConcurrentExecutionAttribute>().ShouldHaveSingleItem();
        filters.OfType<AutomaticRetryAttribute>().ShouldHaveSingleItem().Attempts.ShouldBe(0);
    }

    private static Assignment DueAssignment(int id, Guid person)
    {
        var a = Assignment.Create(person, $"Due {id}", "", 2026, 1, null, null,
            DateTime.Today.AddDays(-10), DateTime.Today.AddDays(3), 0, DateTime.UtcNow);
        typeof(Assignment).GetProperty(nameof(Assignment.Id))!.SetValue(a, id);
        a.AssignCode($"1 26 00{id}");
        a.AddParticipant(person, Relationship.Solver);
        return a;
    }

    private static EmailNotificationService Create(IUnitOfWork uow, IPeopleDirectory directory, IBackgroundJobClient jobs, string? dispatchId = null)
    {
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>()).Returns(new PersonDto { Email = "someone@example.test" });

        var dispatch = Substitute.For<ICurrentDispatchContext>();
        dispatch.DispatchId.Returns(dispatchId);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Application:DaysBeforeDueDateNotification:0"] = "3" })
            .Build();

        // Wednesday 2 December 2026, 06:00 Prague: the 3-working-day reminder covers deadlines on Fri 4 to Mon 7.
        return new EmailNotificationService(uow, directory, mapper, Substitute.For<IEmailService>(), jobs, dispatch, config,
            NullLogger<EmailNotificationService>.Instance, Options.Create(new EmailNotificationOptions()),
            time: new Relay.Unit.Notifications.FixedClock(new DateTimeOffset(2026, 12, 2, 5, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task A_failing_due_assignment_does_not_stop_the_others_and_the_job_does_not_throw()
    {
        var people = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.GetAssignmentsDueBetweenAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>()).Returns([]);
        uow.AssignmentRepository.GetAssignmentsDueBetweenAsync(new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 7))
            .Returns([DueAssignment(1, people[0]), DueAssignment(2, people[1]), DueAssignment(3, people[2])]);
        uow.NotificationRepository.TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>())
            .Returns(call => call.Arg<IReadOnlyCollection<Notification>>().Select(n => n.UserId).ToList());

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(people[1]).Returns(_ => Task.FromException<DirectoryPerson>(new InvalidOperationException("LDAP down for the second")));
        directory.GetPersonAsync(Arg.Is<Guid>(g => g != people[1])).Returns(new DirectoryPerson { DisplayName = "X" });

        var jobs = Substitute.For<IBackgroundJobClient>();
        var sut = Create(uow, directory, jobs);

        await sut.NotifyAssignmentsDueAsync(TestContext.Current.CancellationToken);

        // The first and the third task were handled (one mail each); the second failed and was skipped.
        jobs.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create)).ShouldBe(2);
        await uow.NotificationRepository.Received(2).TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>());
    }

    [Fact]
    public async Task A_dispatch_whose_key_was_already_used_enqueues_no_mail()
    {
        var solver = Guid.NewGuid();
        var assignment = DueAssignment(7, Guid.NewGuid());
        assignment.AddParticipant(solver, Relationship.Solver);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.GetByIdWithIncludesAsync(7).Returns(assignment);
        // An empty result with a dispatch key means every recipient already had the notice.
        uow.NotificationRepository.TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>())
            .Returns(new List<Guid>());

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { DisplayName = "X" });

        var jobs = Substitute.For<IBackgroundJobClient>();
        var sut = Create(uow, directory, jobs, dispatchId: "outbox:99");

        await sut.NotifyReviewRejectedAsync(7, Guid.NewGuid(), "no", TestContext.Current.CancellationToken);

        await uow.NotificationRepository.Received(1).TryAddForDispatchAsync(Arg.Is<string?>(k => k != null), Arg.Any<IReadOnlyCollection<Notification>>());
        jobs.DidNotReceive().Create(Arg.Any<Job>(), Arg.Any<Hangfire.States.IState>());
    }

    [Fact]
    public async Task A_first_dispatch_still_enqueues_the_mail()
    {
        var solver = Guid.NewGuid();
        var assignment = DueAssignment(7, solver);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.GetByIdWithIncludesAsync(7).Returns(assignment);
        uow.NotificationRepository.TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>())
            .Returns(call => call.Arg<IReadOnlyCollection<Notification>>().Select(n => n.UserId).ToList());

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { DisplayName = "X" });

        var jobs = Substitute.For<IBackgroundJobClient>();
        var sut = Create(uow, directory, jobs, dispatchId: "outbox:100");

        await sut.NotifyReviewRejectedAsync(7, Guid.NewGuid(), "no", TestContext.Current.CancellationToken);

        jobs.Received(1).Create(Arg.Any<Job>(), Arg.Any<Hangfire.States.IState>());
    }
    // Section 2 of the batch-5 plan: the address stored from sign-in wins over LDAP; without one LDAP stays the fallback.
    private static async Task<List<string>> RecipientsOfReviewRejected(Guid solver, string? stored, string ldapMail)
    {
        var assignment = DueAssignment(7, solver);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.GetByIdWithIncludesAsync(7).Returns(assignment);
        uow.NotificationRepository.TryAddForDispatchAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Notification>>())
            .Returns(call => call.Arg<IReadOnlyCollection<Notification>>().Select(n => n.UserId).ToList());
        uow.PeopleRepository.GetEmailAsync(Arg.Any<Guid>()).Returns(stored);

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { DisplayName = "X", Email = ldapMail });

        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(c => new PersonDto { DisplayName = "X", Email = c.Arg<DirectoryPerson>().Email });

        var jobs = Substitute.For<IBackgroundJobClient>();
        var config = new ConfigurationBuilder().Build();
        var sut = new EmailNotificationService(uow, directory, mapper, Substitute.For<IEmailService>(), jobs,
            Substitute.For<ICurrentDispatchContext>(), config,
            NullLogger<EmailNotificationService>.Instance, Options.Create(new EmailNotificationOptions()));

        await sut.NotifyReviewRejectedAsync(7, Guid.NewGuid(), "no", TestContext.Current.CancellationToken);

        return jobs.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(c => (Job)c.GetArguments()[0]!)
            .Where(j => j.Method.Name == nameof(IEmailService.SendEmailAsync))
            .SelectMany(j => (IEnumerable<string>)j.Args[2])
            .ToList();
    }

    [Theory]
    [InlineData("other@example.test")]
    [InlineData("Not Found")]
    public async Task A_stored_address_is_used_even_when_ldap_says_something_else(string ldapMail)
    {
        var recipients = await RecipientsOfReviewRejected(Guid.NewGuid(), "stored@example.com", ldapMail);

        recipients.ShouldContain("stored@example.com");
        recipients.ShouldNotContain(ldapMail);
    }

    [Fact]
    public async Task Without_a_stored_address_the_ldap_address_is_used()
    {
        var recipients = await RecipientsOfReviewRejected(Guid.NewGuid(), null, "directory@example.com");

        recipients.ShouldContain("directory@example.com");
    }
}
