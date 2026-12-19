using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Persons.Overview;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>The person page's queries against real SQL Server: roles, status filters, and what the viewer may see.</summary>
public sealed class PersonOverviewQueryTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _person = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private int _departmentId, _otherDepartmentId;
    private int _responsibleOverdue, _responsibleDone, _solver, _created, _elsewhere, _canceled;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 10, DepartmentName = "A", Abbreviation = "A" };
        var otherDepartment = new Department { Code = 20, DepartmentName = "B", Abbreviation = "B" };
        ctx.Departments.AddRange(department, otherDepartment);
        ctx.People.AddRange(new Person { GUID = _person }, new Person { GUID = _other }, new Person { GUID = _admin });
        await ctx.SaveChangesAsync(ct);
        (_departmentId, _otherDepartmentId) = (department.Id, otherDepartment.Id);

        var overdue = Node("26001", "/1/", _other, _person, _departmentId, DateTime.Today.AddDays(-3));
        var done = Node("26002", "/2/", _other, _person, _departmentId, DateTime.Today.AddDays(-20));
        done.ChangeState(State.Completed, DateTime.Today.AddDays(-25));
        var solver = Node("26003", "/3/", _other, _other, _departmentId, DateTime.Today.AddDays(9));
        solver.AddParticipant(_person, Relationship.Solver);
        var created = Node("26004", "/4/", _person, _other, _departmentId, DateTime.Today.AddDays(9));
        var elsewhere = Node("26005", "/5/", _other, _person, _otherDepartmentId, DateTime.Today.AddDays(2));
        var canceled = Node("26006", "/6/", _other, _other, _departmentId, DateTime.Today.AddDays(-5));
        canceled.AddParticipant(_person, Relationship.Informed);
        canceled.ChangeState(State.Canceled, DateTime.Today.AddDays(-6));

        ctx.Assignments.AddRange(overdue, done, solver, created, elsewhere, canceled);
        await ctx.SaveChangesAsync(ct);
        (_responsibleOverdue, _responsibleDone, _solver, _created, _elsewhere, _canceled) =
            (overdue.Id, done.Id, solver.Id, created.Id, elsewhere.Id, canceled.Id);
    }

    private Assignment Node(string code, string path, Guid createdBy, Guid responsible, int department, DateTime deadline)
    {
        var a = Assignment.Create(createdBy, code, "", 2026, 1, null, null, DateTime.Today.AddDays(-40), deadline, 0, DateTime.UtcNow, responsibleGuid: responsible);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(department);
        return a;
    }

    private AssignmentVisibilityContext DepartmentAdmin() => AssignmentVisibilityContext.LockBlind(new AssignmentViewer(_admin, HasDepartmentScope: true));

    [Fact]
    public async Task Admin_sees_every_role_in_their_department_but_nothing_shared_elsewhere()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var all = await repo.GetPersonInvolvementAsync(_person, null, PersonWorkStatus.All, 0, 50, DateTime.Now, DepartmentAdmin(), _departmentId, TestContext.Current.CancellationToken);

        all.Items.Select(i => i.Id).ShouldBe([_responsibleDone, _responsibleOverdue, _solver, _created, _canceled], ignoreOrder: true);
        all.Items.ShouldNotContain(i => i.Id == _elsewhere);
        all.RoleCounts[PersonRole.Responsible].ShouldBe(2);
        all.RoleCounts[PersonRole.Solver].ShouldBe(1);
        all.RoleCounts[PersonRole.Created].ShouldBe(1);
        all.RoleCounts[PersonRole.Informed].ShouldBe(1);
    }

    [Fact]
    public async Task Status_and_role_filters_narrow_the_page()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var ct = TestContext.Current.CancellationToken;

        var overdue = await repo.GetPersonInvolvementAsync(_person, null, PersonWorkStatus.Overdue, 0, 50, DateTime.Now, DepartmentAdmin(), _departmentId, ct);
        overdue.Items.Select(i => i.Id).ShouldBe([_responsibleOverdue]);

        // Completed and Canceled are separate filters.
        var completed = await repo.GetPersonInvolvementAsync(_person, null, PersonWorkStatus.Completed, 0, 50, DateTime.Now, DepartmentAdmin(), _departmentId, ct);
        completed.Items.Select(i => i.Id).ShouldBe([_responsibleDone]);
        var canceled = await repo.GetPersonInvolvementAsync(_person, null, PersonWorkStatus.Canceled, 0, 50, DateTime.Now, DepartmentAdmin(), _departmentId, ct);
        canceled.Items.Select(i => i.Id).ShouldBe([_canceled]);

        var paged = await repo.GetPersonInvolvementAsync(_person, null, PersonWorkStatus.All, 0, 1, DateTime.Now, DepartmentAdmin(), _departmentId, ct);
        paged.Items.Count.ShouldBe(1);
        paged.TotalCount.ShouldBe(5);
    }

    [Fact]
    public async Task Ongoing_is_ongoing_before_its_deadline_and_For_review_is_a_segment_of_its_own()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var setup = CreateContext())
        {
            var created = await setup.Assignments.SingleAsync(x => x.Id == _created, ct);
            created.ChangeState(State.InReview, null);
            await setup.SaveChangesAsync(ct);
        }

        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        // The overdue one is Overdue, the one in review In review: neither is Ongoing.
        var ongoing = await repo.GetPersonInvolvementAsync(_person, null, PersonWorkStatus.Ongoing, 0, 50, DateTime.Now, DepartmentAdmin(), _departmentId, ct);
        ongoing.Items.Select(i => i.Id).ShouldBe([_solver]);
        var review = await repo.GetPersonInvolvementAsync(_person, null, PersonWorkStatus.InReview, 0, 50, DateTime.Now, DepartmentAdmin(), _departmentId, ct);
        review.Items.Select(i => i.Id).ShouldBe([_created]);

        (await repo.CountOngoingCreatedAsync(_person, DateTime.Now, DepartmentAdmin(), _departmentId, ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Responsible_work_feeds_the_stats_and_counts_created_ongoing_separately()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var ct = TestContext.Current.CancellationToken;

        var rows = await repo.GetResponsibleWorkAsync([_person], DateTime.Today.AddMonths(-12), DepartmentAdmin(), _departmentId, ct);
        rows.Count.ShouldBe(2);

        var stats = PersonWorkStats.Compute(rows, DateTime.Now, DateTime.Today.AddMonths(-12), DateTime.Now);
        (stats.Ongoing, stats.Overdue, stats.Closed).ShouldBe((0, 1, 1));

        (await repo.CountOngoingCreatedAsync(_person, DateTime.Now, DepartmentAdmin(), _departmentId, ct)).ShouldBe(1);
    }
}
