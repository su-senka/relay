using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

public sealed class AssignmentVisibilityTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private int _departmentA;
    private int _departmentB;
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();

    private int _ownA, _otherA, _involvedB, _otherB, _respA;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var departmentA = new Department { Code = 10, DepartmentName = "Department A", Abbreviation = "A" };
        var departmentB = new Department { Code = 20, DepartmentName = "Department B", Abbreviation = "B" };
        ctx.Departments.AddRange(departmentA, departmentB);
        ctx.People.Add(new Person { GUID = _viewer });
        ctx.People.Add(new Person { GUID = _stranger });
        await ctx.SaveChangesAsync();
        _departmentA = departmentA.Id;
        _departmentB = departmentB.Id;

        var ownA = Root(_viewer, "10 26 001", "/1/", _departmentA);
        var otherA = Root(_stranger, "10 26 002", "/2/", _departmentA);
        var involvedB = Root(_stranger, "20 26 001", "/3/", _departmentB);
        involvedB.AddParticipant(_viewer, Relationship.Solver);
        var otherB = Root(_stranger, "20 26 002", "/4/", _departmentB);
        var respA = Root(_stranger, "10 26 003", "/5/", _departmentA, responsible: _viewer);

        ctx.Assignments.AddRange(ownA, otherA, involvedB, otherB, respA);
        await ctx.SaveChangesAsync();
        (_ownA, _otherA, _involvedB, _otherB, _respA) = (ownA.Id, otherA.Id, involvedB.Id, otherB.Id, respA.Id);
    }

    private static Assignment Root(Guid createdBy, string code, string path, int departmentId, Guid? responsible = null, int year = 2026)
    {
        var a = Assignment.Create(createdBy, code, "", year, 1, null, null,
            new DateTime(year, 1, 1), new DateTime(year, 12, 31), 0, DateTime.UtcNow,
            responsibleGuid: responsible);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }

    private static AssignmentGridFilters GridFor(int departmentId)
        => new() { Year = 2026, DepartmentId = departmentId, Skip = 0, Take = 100 };

    [Fact]
    public async Task DepartmentScopedViewer_SeesTheWholeDepartment_RegardlessOfInvolvement()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var result = await repo.GetPrimaryByYearWithIncludesAsync(
            GridFor(_departmentA), new AssignmentViewer(_viewer, HasDepartmentScope: true));

        var ids = result.Items.Select(i => i.Assignment.Id).ToList();
        ids.ShouldContain(_ownA);
        ids.ShouldContain(_otherA);
        ids.ShouldNotContain(_involvedB);
        ids.ShouldNotContain(_otherB);
    }

    [Fact]
    public async Task NoDepartmentViewer_SeesOnlyInvolved_AcrossAllDepartments()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var result = await repo.GetPrimaryByYearWithIncludesAsync(
            GridFor(_departmentA), new AssignmentViewer(_viewer, HasDepartmentScope: false));

        var ids = result.Items.Select(i => i.Assignment.Id).ToList();
        ids.ShouldContain(_ownA);
        ids.ShouldContain(_involvedB);
        ids.ShouldNotContain(_otherA);
        ids.ShouldNotContain(_otherB);
    }

    [Fact]
    public async Task PersonalView_IncludesCreatorAndResponsibleOnly_NotJustParticipantRows()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var result = await repo.GetPersonalAssignments(
            new PersonalAssignmentsFilter { PersonGuid = _viewer, Skip = 0, Take = 100 });

        var ids = result.Items.Select(a => a.Id).ToList();
        ids.ShouldContain(_ownA);
        ids.ShouldContain(_respA);
        ids.ShouldContain(_involvedB);
        ids.ShouldNotContain(_otherA);
        ids.ShouldNotContain(_otherB);
    }

    [Fact]
    public async Task PersonalView_FiltersByYear()
    {
        await using var ctx = CreateContext();

        var nextYear = Root(_viewer, "10 27 001", "/6/", _departmentA, year: 2027);
        ctx.Assignments.Add(nextYear);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        var repo = new AssignmentRepository(ctx);

        var thisYear = await repo.GetPersonalAssignments(
            new PersonalAssignmentsFilter { PersonGuid = _viewer, YearFilter = 2026, Skip = 0, Take = 100 });
        var thisYearIds = thisYear.Items.Select(a => a.Id).ToList();
        thisYearIds.ShouldContain(_ownA);
        thisYearIds.ShouldNotContain(nextYear.Id);

        var following = await repo.GetPersonalAssignments(
            new PersonalAssignmentsFilter { PersonGuid = _viewer, YearFilter = 2027, Skip = 0, Take = 100 });
        var followingIds = following.Items.Select(a => a.Id).ToList();
        followingIds.ShouldContain(nextYear.Id);
        followingIds.ShouldNotContain(_ownA);
    }
}
