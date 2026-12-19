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

    // The seed lives in the current year: an open task of a year now over also shows in the year that
    // has begun (AssignmentYear.RunsIn), so a fixed 2026 seed would turn up in the 2027 list from 1 January.
    private static readonly int ThisYear = DateTime.Today.Year;

    private static Assignment Root(Guid createdBy, string code, string path, int departmentId, Guid? responsible = null, int? year = null)
    {
        var y = year ?? ThisYear;
        var a = Assignment.Create(createdBy, code, "", y, 1, null, null,
            new DateTime(y, 1, 1), new DateTime(y, 12, 31), 0, DateTime.UtcNow,
            responsibleGuid: responsible);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }

    private static AssignmentGridFilters GridFor(int departmentId)
        => new() { Year = ThisYear, DepartmentId = departmentId, Skip = 0, Take = 100 };

    [Fact]
    public async Task DepartmentScopedViewer_SeesTheWholeDepartment_RegardlessOfInvolvement()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var result = await repo.GetPrimaryByYearWithIncludesAsync(
            GridFor(_departmentA),
            await repo.LoadVisibilityContextAsync(new AssignmentViewer(_viewer, HasDepartmentScope: true), TestContext.Current.CancellationToken));

        var ids = result.Items.Select(i => i.Assignment.Id).ToList();
        ids.ShouldContain(_ownA);
        ids.ShouldContain(_otherA);
        ids.ShouldContain(_involvedB); // involvement is department-independent
        ids.ShouldNotContain(_otherB);
    }

    [Fact]
    public async Task NoDepartmentViewer_SeesOnlyInvolved_AcrossAllDepartments()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var result = await repo.GetPrimaryByYearWithIncludesAsync(
            GridFor(_departmentA),
            await repo.LoadVisibilityContextAsync(new AssignmentViewer(_viewer, HasDepartmentScope: false), TestContext.Current.CancellationToken));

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

        var nextYear = Root(_viewer, "10 27 001", "/6/", _departmentA, year: ThisYear + 1);
        ctx.Assignments.Add(nextYear);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        var repo = new AssignmentRepository(ctx);

        var thisYear = await repo.GetPersonalAssignments(
            new PersonalAssignmentsFilter { PersonGuid = _viewer, YearFilter = ThisYear, Skip = 0, Take = 100 });
        var thisYearIds = thisYear.Items.Select(a => a.Id).ToList();
        thisYearIds.ShouldContain(_ownA);
        thisYearIds.ShouldNotContain(nextYear.Id);

        var following = await repo.GetPersonalAssignments(
            new PersonalAssignmentsFilter { PersonGuid = _viewer, YearFilter = ThisYear + 1, Skip = 0, Take = 100 });
        var followingIds = following.Items.Select(a => a.Id).ToList();
        followingIds.ShouldContain(nextYear.Id);
        followingIds.ShouldNotContain(_ownA);
    }
}
