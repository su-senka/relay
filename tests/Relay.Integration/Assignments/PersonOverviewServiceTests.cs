using Relay.Infra.Persistence.Context;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Persons.Overview;
using Relay.Core.Features.Departments.Authorization;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// The person page end to end below the controller: who may open a page, what the department list
/// returns, and that the audit line is written. Runs the real repositories on real SQL Server.
/// </summary>
public sealed class PersonOverviewServiceTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _person = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly Guid _superAdmin = Guid.NewGuid();
    private int _departmentId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 10, DepartmentName = "A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);
        _departmentId = department.Id;

        ctx.People.AddRange(
            new Person { GUID = _person, DepartmentId = _departmentId },
            new Person { GUID = _admin, DepartmentId = _departmentId },
            new Person { GUID = _stranger });
        await ctx.SaveChangesAsync(ct);

        department.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _admin, ct));
        var a = Assignment.Create(_person, "Task", "", 2026, 1, null, null, DateTime.Today.AddDays(-5), DateTime.Today.AddDays(-1), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        a.AssignCode("26001");
        a.SetPrimaryDepartment(_departmentId);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync(ct);
    }

    private (PersonOverviewService Service, CapturingLoggerFactory Logs) Create(RelayContext ctx, Guid viewer, bool superAdmin = false)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, viewer.ToString()), .. superAdmin ? [new Claim(ClaimTypes.Role, "SuperAdministrator")] : Array.Empty<Claim>()],
            "test");
        var principal = new ClaimsPrincipal(identity);

        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.PeopleRepository.Returns(new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));

        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(call => new DirectoryPerson
        {
            DisplayName = "Sam Carter - Example Org",
            Guid = call.Arg<Guid>().ToString(),
            Email = "sam@example.com",
            Username = "jnovak"
        });

        var logs = new CapturingLoggerFactory();
        var service = new PersonOverviewService(
            current, uow, new DepartmentAuthorizationService(uow), new AssignmentVisibilityResolver(current, uow), directory, logs);
        return (service, logs);
    }

    [Fact]
    public async Task Department_list_returns_every_member_with_their_load()
    {
        await using var ctx = CreateContext();
        var (service, _) = Create(ctx, _admin);

        var people = await service.GetDepartmentPeopleAsync(_departmentId, TestContext.Current.CancellationToken);

        people.Count.ShouldBe(2);
        var mine = people.Single(p => p.Guid == _person);
        // Their one task is past its deadline: Overdue, not Ongoing.
        (mine.Name, mine.Ongoing, mine.Overdue).ShouldBe(("Sam Carter", 0, 1));
        (people.Single(p => p.Guid == _admin).Ongoing, people.Single(p => p.Guid == _admin).Overdue).ShouldBe((0, 0));
    }

    [Fact]
    public async Task Department_list_is_refused_to_non_admins()
    {
        await using var ctx = CreateContext();
        var (service, _) = Create(ctx, _person);

        await Should.ThrowAsync<UnauthorizedAccessException>(() => service.GetDepartmentPeopleAsync(_departmentId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Overview_opens_for_self_department_admin_and_super_admin_but_not_a_stranger()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        foreach (var (viewer, super) in new[] { (_person, false), (_admin, false), (_superAdmin, true) })
        {
            var (service, _) = Create(ctx, viewer, super);
            var overview = await service.GetOverviewAsync(_person, 12, null, ct);
            overview.Person.Name.ShouldBe("Sam Carter");
            (overview.Stats.Ongoing, overview.Stats.Overdue).ShouldBe((0, 1));
        }

        var (denied, _) = Create(ctx, _stranger);
        await Should.ThrowAsync<UnauthorizedAccessException>(() => denied.GetOverviewAsync(_person, 12, null, ct));
        await Should.ThrowAsync<UnauthorizedAccessException>(() => denied.GetAssignmentsAsync(_person, null, PersonWorkStatus.All, 0, 25, ct));
    }

    [Fact]
    public async Task Looking_at_someone_else_is_audited_but_looking_at_yourself_is_not()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var (asAdmin, adminLogs) = Create(ctx, _admin);
        await asAdmin.GetOverviewAsync(_person, 12, null, ct);
        adminLogs.Lines.ShouldContain(l => l.Contains("AUDIT person-page") && l.Contains(_admin.ToString()) && l.Contains(_person.ToString()));

        var (asSelf, selfLogs) = Create(ctx, _person);
        await asSelf.GetOverviewAsync(_person, 12, null, ct);
        selfLogs.Lines.ShouldBeEmpty();
    }

    private sealed class CapturingLoggerFactory : ILoggerFactory
    {
        public List<string> Lines { get; } = [];
        public ILogger CreateLogger(string categoryName) => new Capture(this, categoryName);
        public void AddProvider(ILoggerProvider provider) { }
        public void Dispose() { }

        private sealed class Capture(CapturingLoggerFactory owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (category == PersonOverviewService.AuditCategory)
                    owner.Lines.Add(formatter(state, exception));
            }
        }
    }
}
