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
/// Who hears of a cancel or reopen: the Responsible now gets
/// change notices; people on the ancestor hear of the cascade from its own notice; everyone else on
/// the carried-along tasks gets exactly one notice listing theirs, "Task changes" respected.
/// </summary>
public sealed class CascadeNoticeRecipientsTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _actor = Guid.NewGuid();
    private readonly Guid _rootOwner = Guid.NewGuid();
    private readonly Guid _rootSolver = Guid.NewGuid();
    private readonly Guid _onTwo = Guid.NewGuid();
    private readonly Guid _childOwner = Guid.NewGuid();
    private readonly Guid _muted = Guid.NewGuid();

    private int _root, _child, _grandchild;

    // root (Responsible rootOwner, Solver rootSolver — also on child)
    //  └─ child (Responsible childOwner, Solver onTwo, Informed muted with "Task changes" off)
    //      └─ grandchild (Solver onTwo)
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        foreach (var g in new[] { _actor, _rootOwner, _rootSolver, _onTwo, _childOwner, _muted })
            ctx.People.Add(new Person { GUID = g });
        var department = new Department { Code = 9, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);

        var root = Node("/1/", "9 26 001", null, department.Id, _rootOwner);
        root.AddParticipant(_rootSolver, Relationship.Solver);
        ctx.Assignments.Add(root);
        await ctx.SaveChangesAsync(ct);

        var child = Node("/1/1/", "9 26 001 01", root.Id, department.Id, _childOwner);
        child.AddParticipant(_onTwo, Relationship.Solver);
        child.AddParticipant(_rootSolver, Relationship.Coworker);
        child.AddParticipant(_muted, Relationship.Informed);
        ctx.Assignments.Add(child);
        await ctx.SaveChangesAsync(ct);

        var grandchild = Node("/1/1/1/", "9 26 001 01 01", child.Id, department.Id, _childOwner);
        grandchild.AddParticipant(_onTwo, Relationship.Solver);
        ctx.Assignments.Add(grandchild);
        ctx.Set<TaskUserNotification>().Add(new TaskUserNotification { UserId = _muted, TaskId = child.Id, Settings = NotificationSettingFlags.None });
        await ctx.SaveChangesAsync(ct);

        (_root, _child, _grandchild) = (root.Id, child.Id, grandchild.Id);
    }

    [Fact]
    public async Task The_Responsible_gets_the_change_notice()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        await using (var ctx = CreateContext())
            await CreateService(ctx, jobs).NotifyAsync(new AssignmentEditedNotification(
                _root, _actor, DateTime.UtcNow, false, [], [], ["AssignmentRenamed"],
                [new() { Field = "Name", From = "A", To = "B" }]), TestContext.Current.CancellationToken);

        (await InApp(NotificationType.AssignmentEdited)).ShouldBe([_rootOwner, _rootSolver], ignoreOrder: true);
    }

    [Fact]
    public async Task Each_person_off_the_ancestor_gets_one_notice_of_the_cascade()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        await using (var ctx = CreateContext())
            await CreateService(ctx, jobs).NotifyCascadeAsync(
                new AssignmentCascadeNotification(_root, _actor, Canceled: true, [_child, _grandchild]),
                TestContext.Current.CancellationToken);

        // rootOwner and rootSolver heard from the root's own notice; muted switched it off.
        (await InApp(NotificationType.AncestorCanceled)).ShouldBe([_onTwo, _childOwner], ignoreOrder: true);

        var mails = jobs.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(c => (Job)c.GetArguments()[0]!)
            .Where(j => j.Method.Name == nameof(IEmailService.SendEmailAsync))
            .ToList();
        mails.Select(j => ((IEnumerable<string>)j.Args[2]).Single()).ShouldBe([Mail(_onTwo), Mail(_childOwner)], ignoreOrder: true);

        // onTwo is on both sub-tasks: one mail, naming both.
        var body = (string)mails.Single(j => ((IEnumerable<string>)j.Args[2]).Single() == Mail(_onTwo)).Args[1];
        body.ShouldContain("9 26 001 01");
        body.ShouldContain("9 26 001 01 01");
        ((string)mails[0].Args[0]).ShouldContain("Parent task canceled");
    }

    /// <summary>
    /// Under a locked root, someone on the sub-tasks only may not open the root: their notice says
    /// that it happened but not which task, nor its note.
    /// </summary>
    [Fact]
    public async Task A_locked_ancestor_is_not_named_to_whoever_may_not_open_it()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var ctx = CreateContext())
        {
            var root = await ctx.Assignments.SingleAsync(a => a.Id == _root, ct);
            root.Lock(_rootOwner, DateTime.UtcNow);
            await ctx.SaveChangesAsync(ct);
        }

        var jobs = Substitute.For<IBackgroundJobClient>();
        await using (var ctx = CreateContext())
            await CreateService(ctx, jobs).NotifyCascadeAsync(
                new AssignmentCascadeNotification(_root, _actor, Canceled: true, [_child, _grandchild], Note: "Reason for canceling"), ct);

        var mail = jobs.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(c => (Job)c.GetArguments()[0]!)
            .Where(j => j.Method.Name == nameof(IEmailService.SendEmailAsync))
            .Single(j => ((IEnumerable<string>)j.Args[2]).Single() == Mail(_onTwo));
        var subject = (string)mail.Args[0];
        var body = System.Net.WebUtility.HtmlDecode((string)mail.Args[1]);

        subject.ShouldStartWith("Relay task 9 26 001 01 - ");
        body.ShouldContain("a parent task you can't access");
        body.ShouldNotContain("Task 9 26 001<"); // the root's name; the sub-tasks' names go on ("… 01")
        body.ShouldNotContain("Reason for canceling");
        body.ShouldContain("9 26 001 01 01");
    }

    private async Task<List<Guid>> InApp(NotificationType type)
    {
        await using var read = CreateContext();
        return await read.Notifications.Where(n => n.Type == type).Select(n => n.UserId).ToListAsync(TestContext.Current.CancellationToken);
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

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>())
            .Returns(c => new DirectoryPerson { Guid = c.Arg<Guid>().ToString(), Email = Mail(c.Arg<Guid>()) });
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(c => new PersonDto { Guid = c.Arg<DirectoryPerson>().Guid, Email = c.Arg<DirectoryPerson>().Email });

        return new EmailNotificationService(
            unitOfWork, directory, mapper, Substitute.For<IEmailService>(), jobs,
            Substitute.For<ICurrentDispatchContext>(), new ConfigurationBuilder().Build(),
            NullLogger<EmailNotificationService>.Instance, Options.Create(new EmailNotificationOptions()));
    }

    private Assignment Node(string path, string code, int? parentId, int departmentId, Guid owner)
    {
        var a = Assignment.Create(_actor, "Task " + code, "", 2026, 0, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
