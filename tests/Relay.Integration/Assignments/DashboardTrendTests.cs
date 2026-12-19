using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// "Tasks over time": completed and created per month,
/// both only inside the chart's calendar year, every level, year-transfer copies not created.
/// </summary>
public sealed class DashboardTrendTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _viewer = Guid.NewGuid();
    private int _department;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 11, DepartmentName = "Department T", Abbreviation = "T" };
        var other = new Department { Code = 12, DepartmentName = "Department O", Abbreviation = "O" };
        ctx.Departments.AddRange(department, other);
        ctx.People.Add(new Person { GUID = _viewer });
        await ctx.SaveChangesAsync(ct);
        _department = department.Id;

        // Created in February, completed in March: one of each.
        var february = Node("/1/", 1, null, created: new DateTime(2026, 2, 10), department.Id);
        february.ChangeState(State.Completed, new DateTime(2026, 3, 5));
        // Planned in December 2025 for 2026: not created in the 2026 chart.
        var december = Node("/2/", 1, null, created: new DateTime(2025, 12, 15), department.Id);
        // A year-transfer copy: not new work.
        var copy = Node("/3/", 1, null, created: new DateTime(2026, 1, 2), department.Id);
        // Another department: not in this chart at all.
        var elsewhere = Node("/4/", 1, null, created: new DateTime(2026, 2, 1), other.Id);
        ctx.Assignments.AddRange(february, december, copy, elsewhere);
        await ctx.SaveChangesAsync(ct);
        copy.SetTransferredFrom(december.Id);

        // A sub-task created in February, closed in January of the next year: created yes,
        // completed not in this chart.
        var child = Node("/1/1/", 2, february.Id, created: new DateTime(2026, 2, 20), department.Id);
        child.ChangeState(State.Completed, new DateTime(2027, 1, 10));
        ctx.Assignments.Add(child);
        await ctx.SaveChangesAsync(ct);
    }

    private Assignment Node(string path, int level, int? parentId, DateTime created, int departmentId)
    {
        var a = Assignment.Create(_viewer, $"Task {path}", "", 2026, level, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, created);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode($"26{path.Replace("/", "")}");
        a.SetPrimaryDepartment(departmentId);
        return a;
    }

    [Fact]
    public async Task Counts_completed_and_created_only_inside_the_calendar_year()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_viewer, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        (await repo.GetMonthlyCompletionCountsAsync(_department, 2026, visibility))
            .ShouldBe(new Dictionary<int, int> { [3] = 1 });
        (await repo.GetMonthlyCreationCountsAsync(_department, 2026, visibility))
            .ShouldBe(new Dictionary<int, int> { [2] = 2 });
    }
}
