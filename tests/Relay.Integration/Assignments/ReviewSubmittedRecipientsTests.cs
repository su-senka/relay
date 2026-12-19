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
/// "Submitted for review" reaches the people who may approve: on a top-level assignment that
/// includes whoever holds its position holder function now.
/// Recipients are read from the in-app notifications and from the e-mail job's address list.
/// </summary>
public sealed class ReviewSubmittedRecipientsTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _holder = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _holderDeputy = Guid.NewGuid();
    private readonly Guid _ownerDeputy = Guid.NewGuid();

    private int _top, _sub;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        ctx.People.AddRange(new Person { GUID = _holderDeputy }, new Person { GUID = _ownerDeputy });
        await ctx.SaveChangesAsync(ct);
        ctx.People.AddRange(
            new Person { GUID = _creator }, new Person { GUID = _owner, DeputyGuid = _ownerDeputy },
            new Person { GUID = _holder, DeputyGuid = _holderDeputy }, new Person { GUID = _solver });
        var department = new Department { Code = 1000, DepartmentName = "Department", Abbreviation = "C" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);

        var function = new Position { DepartmentId = department.Id, ManagerGuid = _holder, Abbreviation = "CFO", PositionName = "Chief Financial Officer" };
        ctx.Positions.Add(function);
        await ctx.SaveChangesAsync(ct);

        var top = Node("/1/", "1000 26 001", null, department.Id);
        top.SetPosition(function.Id);
        ctx.Assignments.Add(top);
        await ctx.SaveChangesAsync(ct);
        _top = top.Id;

        var sub = Node("/1/1/", "1000 26 001 001", top.Id, department.Id);
        ctx.Assignments.Add(sub);
        await ctx.SaveChangesAsync(ct);
        _sub = sub.Id;
    }

    [Fact]
    public async Task TopLevel_NotifiesThePositionsHolder_InAppAndByEmail()
    {
        var (inApp, mail) = await SubmitAsync(_top);

        // The holder's deputy may approve too.
        inApp.ShouldBe([_creator, _owner, _holder, _holderDeputy], ignoreOrder: true);
        mail.ShouldContain(Mail(_holder));
    }

    [Fact]
    public async Task SubTask_DoesNotNotifyTheParentsPositionHolder()
    {
        var (inApp, mail) = await SubmitAsync(_sub);

        inApp.ShouldBe([_creator, _owner, _ownerDeputy], ignoreOrder: true);
        mail.ShouldNotContain(Mail(_holder));
    }

    [Fact]
    public async Task TheActor_GetsNeitherTheEmailNorAnInAppNotice()
    {
        // no notice of your own action.
        var (inApp, mail) = await SubmitAsync(_top, actor: _holder);

        inApp.ShouldNotContain(_holder);
        mail.ShouldNotContain(Mail(_holder));
    }

    private async Task<(List<Guid> InApp, List<string> Mail)> SubmitAsync(int assignmentId, Guid? actor = null)
    {
        var ct = TestContext.Current.CancellationToken;
        var jobs = Substitute.For<IBackgroundJobClient>();

        await using (var ctx = CreateContext())
            await CreateService(ctx, jobs).NotifyReviewSubmittedAsync(assignmentId, actor ?? _solver, cancellationToken: ct);

        await using var read = CreateContext();
        var inApp = await read.Notifications
            .Where(n => n.Type == NotificationType.AssignmentInReview)
            .Select(n => n.UserId)
            .ToListAsync(ct);

        var job = jobs.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(c => (Job)c.GetArguments()[0]!)
            .Single(j => j.Method.Name == nameof(IEmailService.SendEmailAsync));
        var mail = ((IEnumerable<string>)job.Args[2]).ToList();

        return (inApp, mail);
    }

    private static string Mail(Guid guid) => $"{guid:N}@example.test";

    private static EmailNotificationService CreateService(RelayContext ctx, IBackgroundJobClient jobs)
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

        // Each person resolves to an address of their own, so the e-mail list names who got it.
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>())
            .Returns(c => new DirectoryPerson { Guid = c.Arg<Guid>().ToString(), Email = Mail(c.Arg<Guid>()) });
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(c => new PersonDto { Guid = c.Arg<DirectoryPerson>().Guid, Email = c.Arg<DirectoryPerson>().Email });

        return new EmailNotificationService(
            unitOfWork,
            directory,
            mapper,
            Substitute.For<IEmailService>(),
            jobs,
            Substitute.For<ICurrentDispatchContext>(),
            new ConfigurationBuilder().Build(),
            NullLogger<EmailNotificationService>.Instance,
            Options.Create(new EmailNotificationOptions()));
    }

    private Assignment Node(string path, string code, int? parentId, int departmentId)
    {
        var a = Assignment.Create(_creator, "Task", "", 2026, 1, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 100, DateTime.UtcNow, responsibleGuid: _owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        a.AddParticipant(_solver, Relationship.Solver);
        return a;
    }
}
