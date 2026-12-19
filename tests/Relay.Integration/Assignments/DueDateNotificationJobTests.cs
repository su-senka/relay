using Relay.Core.Common.Calendar;
using Hangfire;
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
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// The due-date job runs under Hangfire, so every in-app notification carries a dispatch key and
/// the dedup lookup queries the context once per assignment. Production failed with "There is
/// already an open DataReader" while the due assignments were still streamed from the same
/// connection (no MARS). Runs against real SQL Server without MARS, like production. Since UX plan
/// 2026-12, phase 7: working days at a fixed clock, Solver/Coworker/Responsible, one overdue reminder.
/// </summary>
public sealed class DueDateNotificationJobTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _secondSolver = Guid.NewGuid();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _informed = Guid.NewGuid();
    private readonly Guid _lateSolver = Guid.NewGuid();
    private readonly Guid _reviewSolver = Guid.NewGuid();

    // 06:00 Prague on Wednesday 2 and Thursday 3 December 2026.
    private static readonly DateTimeOffset Wednesday = new(2026, 12, 2, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Thursday = new(2026, 12, 3, 5, 0, 0, TimeSpan.Zero);

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 1, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        foreach (var g in new[] { _solver, _secondSolver, _owner, _informed, _lateSolver, _reviewSolver })
            ctx.People.Add(new Person { GUID = g });
        await ctx.SaveChangesAsync();

        // Two due in 3 working days (Mon 7 Dec; the second with a stray time of day): the second one is read
        // only after the first one's notifications were written, exactly where a streamed reader would still be open.
        Add(ctx, department, 1, new DateTime(2026, 12, 7), _solver, State.Ongoing).AddParticipant(_informed, Relationship.Informed);
        Add(ctx, department, 2, new DateTime(2026, 12, 7, 14, 0, 0), _secondSolver, State.Ongoing);
        // Deadline yesterday: overdue. The same in In review: nothing.
        Add(ctx, department, 3, new DateTime(2026, 12, 1), _lateSolver, State.Ongoing);
        Add(ctx, department, 4, new DateTime(2026, 12, 1), _reviewSolver, State.InReview);
        await ctx.SaveChangesAsync();
    }

    private Assignment Add(RelayContext ctx, Department department, int i, DateTime deadline, Guid solver, State state)
    {
        var a = Assignment.Create(solver, $"Due {i}", "", 2026, 1, null, null,
            new DateTime(2026, 11, 1), deadline, 0, DateTime.UtcNow, responsibleGuid: _owner);
        a.AssignHierarchyPath(HierarchyId.Parse($"/{i}/"));
        a.AssignCode($"1 26 00{i}");
        a.SetPrimaryDepartment(department.Id);
        a.AddParticipant(solver, Relationship.Solver);
        if (state != State.Ongoing)
            a.ChangeState(state, null);
        ctx.Assignments.Add(a);
        return a;
    }

    private async Task RunAsync(DateTimeOffset at, string dispatchId)
    {
        await using var ctx = CreateContext();
        await CreateService(ctx, dispatchId, at).NotifyAssignmentsDueAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<Guid>> Notified(NotificationType type)
    {
        await using var read = CreateContext();
        return await read.Notifications.Where(n => n.Type == type).Select(n => n.UserId)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task NotifyAssignmentsDue_UnderHangfireDispatch_NotifiesEveryDueAssignment()
    {
        await RunAsync(Wednesday, "job:42");

        // Solver and Responsible of each; not Informed.
        (await Notified(NotificationType.AssignmentDue)).ShouldBe([_solver, _owner, _secondSolver, _owner], ignoreOrder: true);
    }

    [Fact]
    public async Task The_overdue_reminder_comes_once_and_never_for_a_task_in_review()
    {
        await RunAsync(Wednesday, "job:1");
        await RunAsync(Thursday, "job:2");

        (await Notified(NotificationType.AssignmentOverdue)).ShouldBe([_lateSolver, _owner], ignoreOrder: true);
        (await Notified(NotificationType.AssignmentDue)).ShouldNotContain(_reviewSolver);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static EmailNotificationService CreateService(RelayContext ctx, string dispatchId, DateTimeOffset now)
    {
        var unitOfWork = new UnitOfWork(ctx,
            new AssignmentRepository(ctx),
            Substitute.For<IAttachmentsRepository>(),
            Substitute.For<ICategoriesRepository>(),
            Substitute.For<ISectionsRepository>(),
            Substitute.For<ICommentsRepo>(),
            Substitute.For<IPositionsRepository>(),
            Substitute.For<IPeopleRepository>(),
            Substitute.For<IReservationsRepository>(),
            Substitute.For<ITagRepository>(),
            Substitute.For<IDepartmentsRepository>(),
            Substitute.For<INotificationSettingsRepository>(),
            new NotificationRepository(ctx),
            Substitute.For<IProfilePhotoRepository>());

        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(new PersonDto { Email = "someone@example.test" });

        var dispatch = Substitute.For<ICurrentDispatchContext>();
        dispatch.DispatchId.Returns(dispatchId);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Application:DaysBeforeDueDateNotification:0"] = "1",
                ["Application:DaysBeforeDueDateNotification:1"] = "3",
            })
            .Build();

        return new EmailNotificationService(
            unitOfWork,
            Substitute.For<IPeopleDirectory>(),
            mapper,
            Substitute.For<IEmailService>(),
            Substitute.For<IBackgroundJobClient>(),
            dispatch,
            config,
            NullLogger<EmailNotificationService>.Instance,
            Options.Create(new EmailNotificationOptions()),
            time: new FixedClock(now),
            calendar: new WorkingCalendar(new CalendarOptions { TimeZone = "Europe/Prague", Holidays = HolidaySets.Czech }));
    }
}
