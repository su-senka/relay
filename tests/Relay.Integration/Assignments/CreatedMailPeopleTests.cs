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
/// The "task created" mail names the people as Detail does: level 1 its position holder ("ABBR – Position") and no Responsible, level 2+ the Responsible by name.
/// </summary>
public sealed class CreatedMailPeopleTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    // Someone to send the mail to: the creator gets none of their own.
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _holder = Guid.NewGuid();
    private readonly Guid _owner = Guid.NewGuid();
    private int _root, _child;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        foreach (var g in new[] { _creator, _holder, _owner, _solver })
            ctx.People.Add(new Person { GUID = g });
        var department = new Department { Code = 11, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);

        var function = new Position { DepartmentId = department.Id, ManagerGuid = _holder, Abbreviation = "CFO", PositionName = "Chief Financial Officer" };
        ctx.Set<Position>().Add(function);
        await ctx.SaveChangesAsync(ct);

        var root = Node("/1/", "11 26 001", null, department.Id, _creator);
        root.SetPosition(function.Id);
        root.AddParticipant(_solver, Relationship.Solver);
        ctx.Assignments.Add(root);
        await ctx.SaveChangesAsync(ct);

        var child = Node("/1/1/", "11 26 001 01", root.Id, department.Id, _owner);
        ctx.Assignments.Add(child);
        await ctx.SaveChangesAsync(ct);

        (_root, _child) = (root.Id, child.Id);
    }

    [Fact]
    public async Task Level_one_names_the_PositionHolder_and_no_Responsible()
    {
        var body = await CreatedMail(_root);

        body.ShouldContain("Responsible");
        body.ShouldContain("CFO – Chief Financial Officer");
        body.ShouldNotContain(Name(_owner));
    }

    [Fact]
    public async Task Level_two_names_the_Responsible()
    {
        var body = await CreatedMail(_child);

        body.ShouldContain("Responsible");
        body.ShouldContain(Name(_owner));
        body.ShouldNotContain("CFO – Chief Financial Officer");
    }

    private async Task<string> CreatedMail(int id)
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        await using (var ctx = CreateContext())
            await CreateService(ctx, jobs).NotifyAssignmentCreatedAsync(id, TestContext.Current.CancellationToken);

        return jobs.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(c => (Job)c.GetArguments()[0]!)
            .Where(j => j.Method.Name == nameof(IEmailService.SendEmailAsync))
            .Select(j => System.Net.WebUtility.HtmlDecode((string)j.Args[1]))
            .ShouldHaveSingleItem();
    }

    private static string Name(Guid guid) => $"Person {guid:N}";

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
            .Returns(c => new DirectoryPerson { Guid = c.Arg<Guid>().ToString(), Email = $"{c.Arg<Guid>():N}@example.test", DisplayName = Name(c.Arg<Guid>()) });
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>())
            .Returns(c => c.Arg<DirectoryPerson>() is var u
                ? new PersonDto { Guid = u.Guid, Email = u.Email, DisplayName = u.DisplayName }
                : null!);

        return new EmailNotificationService(
            unitOfWork, directory, mapper, Substitute.For<IEmailService>(), jobs,
            Substitute.For<ICurrentDispatchContext>(), new ConfigurationBuilder().Build(),
            NullLogger<EmailNotificationService>.Instance, Options.Create(new EmailNotificationOptions()));
    }

    private Assignment Node(string path, string code, int? parentId, int departmentId, Guid owner)
    {
        var a = Assignment.Create(_creator, "Task " + code, "", 2026, 0, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
