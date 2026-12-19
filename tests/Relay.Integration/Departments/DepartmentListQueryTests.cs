using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Departments.Queries.SearchDepartments;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Departments;

/// <summary>
/// The department list loads with every page for admins. It needs each department's admins, not the department's
/// task links: loading those made the query grow with the number of tasks.
/// </summary>
public sealed class DepartmentListQueryTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _admin = Guid.NewGuid();
    private int _department;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var admin = new Person { GUID = _admin };
        var department = new Department { Code = 4817, DepartmentName = "Listed department", Abbreviation = "CS", Admins = [admin] };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);

        var task = Assignment.Create(_admin, "Department task", "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _admin);
        task.AssignHierarchyPath(HierarchyId.Parse("/48171/"));
        task.AssignCode("4817 26 001");
        task.SetPrimaryDepartment(department.Id);
        // The primary department is also a task link (AssignmentDepartments).
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(ct);

        _department = department.Id;
    }

    [Fact]
    public async Task Every_department_comes_with_its_admins_and_without_its_task_links()
    {
        await using var ctx = CreateContext();

        var departments = await new DepartmentsRepository(ctx).SearchByCodeAsync(SearchDepartmentsQuery.All, int.MaxValue);

        var department = departments.Single(u => u.Id == _department);
        department.Admins.Select(a => a.GUID).ShouldBe([_admin]);
        department.AssignmentDepartments.ShouldBeEmpty();
        (await ctx.AssignmentDepartments.CountAsync(a => a.DepartmentId == _department, TestContext.Current.CancellationToken)).ShouldBe(1);
    }
}
