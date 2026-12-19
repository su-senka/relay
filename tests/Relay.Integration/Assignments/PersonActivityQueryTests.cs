using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// The activity calendar's query against real SQL Server: the person's own saves, each once, and
/// their comments, only in the window and only on tasks the viewer may see.
/// </summary>
public sealed class PersonActivityQueryTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime From = new(2026, 1, 1);
    private static readonly DateTime To = new(2027, 1, 1);

    private readonly Guid _person = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private int _departmentId, _inDepartment, _elsewhere;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 10, DepartmentName = "A", Abbreviation = "A" };
        var otherDepartment = new Department { Code = 20, DepartmentName = "B", Abbreviation = "B" };
        ctx.Departments.AddRange(department, otherDepartment);
        ctx.People.AddRange(new Person { GUID = _person }, new Person { GUID = _other }, new Person { GUID = _admin });
        await ctx.SaveChangesAsync(Ct);
        _departmentId = department.Id;

        var inDepartment = Node("26001", "/1/", department.Id);
        var elsewhere = Node("26002", "/2/", otherDepartment.Id);
        ctx.Assignments.AddRange(inDepartment, elsewhere);
        await ctx.SaveChangesAsync(Ct);
        (_inDepartment, _elsewhere) = (inDepartment.Id, elsewhere.Id);
    }

    private Assignment Node(string code, string path, int department)
    {
        var a = Assignment.Create(_other, code, "", 2026, 1, null, null, From, To.AddDays(-1), 0, DateTime.UtcNow, responsibleGuid: _person);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(department);
        a.AddDepartment(department);
        return a;
    }

    private AssignmentVisibilityContext DepartmentAdmin() => AssignmentVisibilityContext.LockBlind(new AssignmentViewer(_admin, HasDepartmentScope: true));

    private async Task LogAsync(int assignmentId, Guid actor, DateTime atUtc, Guid? correlation = null, bool system = false,
        AssignmentChangeKind kind = AssignmentChangeKind.Renamed)
    {
        await using var ctx = CreateContext();
        ctx.ChangeLog.Add(new AssignmentChangeLogEntry
        {
            AssignmentId = assignmentId, ActorGuid = actor, OccurredAtUtc = atUtc, Kind = kind,
            IsSystemGenerated = system, CorrelationId = correlation ?? Guid.NewGuid(),
        });
        await ctx.SaveChangesAsync(Ct);
    }

    private async Task CommentAsync(int assignmentId, Guid author, DateTime atLocal)
    {
        await using var ctx = CreateContext();
        ctx.Comments.Add(new Comment { AssignmentId = assignmentId, AuthorGuid = author, DateCreated = atLocal, Text = "<p>x</p>" });
        await ctx.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task One_stamp_per_save_of_the_person_and_one_per_comment()
    {
        var save = Guid.NewGuid();
        await LogAsync(_inDepartment, _person, new DateTime(2026, 3, 2, 9, 0, 0), save, kind: AssignmentChangeKind.Renamed);
        await LogAsync(_inDepartment, _person, new DateTime(2026, 3, 2, 9, 0, 1), save, kind: AssignmentChangeKind.DatesChanged);
        await LogAsync(_inDepartment, _person, new DateTime(2026, 4, 1, 9, 0, 0), kind: AssignmentChangeKind.AttachmentAdded);
        await CommentAsync(_inDepartment, _person, new DateTime(2026, 3, 3, 10, 0, 0));

        await using var ctx = CreateContext();
        var stamps = await new AssignmentRepository(ctx).GetActivityStampsAsync(_person, From, To, DepartmentAdmin(), _departmentId, Ct);

        // The rename and re-date are one save: the earlier time of the two.
        stamps.SavesUtc.Order().ShouldBe([new DateTime(2026, 3, 2, 9, 0, 0), new DateTime(2026, 4, 1, 9, 0, 0)]);
        stamps.CommentsLocal.ShouldBe([new DateTime(2026, 3, 3, 10, 0, 0)]);
    }

    [Fact]
    public async Task Leaves_out_others_the_system_the_window_s_outside_and_tasks_the_viewer_cannot_see()
    {
        await LogAsync(_inDepartment, _other, new DateTime(2026, 5, 1));
        await LogAsync(_inDepartment, _person, new DateTime(2026, 5, 2), system: true);
        await LogAsync(_inDepartment, _person, new DateTime(2025, 12, 31, 12, 0, 0));
        await LogAsync(_elsewhere, _person, new DateTime(2026, 5, 3));
        await CommentAsync(_inDepartment, _other, new DateTime(2026, 5, 4));
        await CommentAsync(_elsewhere, _person, new DateTime(2026, 5, 5));

        await using var ctx = CreateContext();
        var stamps = await new AssignmentRepository(ctx).GetActivityStampsAsync(_person, From, To, DepartmentAdmin(), _departmentId, Ct);

        stamps.SavesUtc.ShouldBeEmpty();
        stamps.CommentsLocal.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_sub_task_created_by_the_person_counts_though_it_is_written_as_system()
    {
        await LogAsync(_inDepartment, _person, new DateTime(2026, 6, 1), system: true, kind: AssignmentChangeKind.SubAssignmentCreated);

        await using var ctx = CreateContext();
        var stamps = await new AssignmentRepository(ctx).GetActivityStampsAsync(_person, From, To, DepartmentAdmin(), _departmentId, Ct);

        stamps.SavesUtc.ShouldBe([new DateTime(2026, 6, 1)]);
    }
}
