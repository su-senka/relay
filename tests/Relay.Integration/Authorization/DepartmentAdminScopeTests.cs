using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// The department-admin rule, against SQL Server with real repositories: a department admin acts on the tasks
/// of the department they administer — judged by the task's primary department — and on nothing else
///.
///
/// The caller's department arrives as the <c>locality</c> claim, which carries the department <b>code</b>
/// (e.g. 1000), while <c>IsDepartmentAdminAsync</c> looks the department up by <b>Id</b>. So the fixture is
/// built twice over:
/// <list type="bullet">
/// <item>Prod-shaped departments (Id ≠ Code, as after the ETL: Id 1, Code 1000): the admin of the task's
/// own department must be allowed.</item>
/// <item>Departments whose Code equals their Id: then the claim does resolve to the caller's department, and
/// the admin of department A must still be refused on a task of department B.</item>
/// </list>
/// The admin is never a participant, creator or responsible, so only the department-admin rule can
/// grant them anything.
/// </summary>
public sealed class DepartmentAdminScopeTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _adminOfA = Guid.NewGuid();
    private readonly Guid _adminOfB = Guid.NewGuid();

    // ---- Prod-shaped codes: the admin of the task's own department ----

    [Fact]
    public async Task AdminOfPrimaryDepartment_CanEditTask_WhenCodeDiffersFromId()
    {
        var (departmentA, _) = await SeedDepartmentsAsync(codeEqualsId: false);
        var task = await SeedTaskAsync(departmentA, locked: false);

        await using var ctx = CreateContext();
        (await Sut(ctx).CanEditAssignmentAsync(task, Caller(_adminOfA, departmentA.Code))).ShouldBeTrue();
    }

    [Fact]
    public async Task AdminOfPrimaryDepartment_CanApproveReview_WhenCodeDiffersFromId()
    {
        var (departmentA, _) = await SeedDepartmentsAsync(codeEqualsId: false);
        var task = await SeedTaskAsync(departmentA, locked: false);

        await using var ctx = CreateContext();
        (await Sut(ctx).CanApproveReviewAsync(task, Caller(_adminOfA, departmentA.Code))).ShouldBeTrue();
    }

    // ---- Codes that resolve: the admin of another department ----

    [Fact]
    public async Task AdminOfOtherDepartment_CannotEditTask()
    {
        var (departmentA, departmentB) = await SeedDepartmentsAsync(codeEqualsId: true);
        var taskOfB = await SeedTaskAsync(departmentB, locked: false);

        await using var ctx = CreateContext();
        (await Sut(ctx).CanEditAssignmentAsync(taskOfB, Caller(_adminOfA, departmentA.Code))).ShouldBeFalse();
    }

    [Fact]
    public async Task AdminOfOtherDepartment_CannotWriteAttachments()
    {
        var (departmentA, departmentB) = await SeedDepartmentsAsync(codeEqualsId: true);
        var taskOfB = await SeedTaskAsync(departmentB, locked: false);

        await using var ctx = CreateContext();
        (await Sut(ctx).CanWriteAttachmentsAsync(taskOfB, Caller(_adminOfA, departmentA.Code))).ShouldBeFalse();
    }

    [Fact]
    public async Task AdminOfOtherDepartment_CannotReadAttachments_OfLockedTask()
    {
        var (departmentA, departmentB) = await SeedDepartmentsAsync(codeEqualsId: true);
        var lockedTaskOfB = await SeedTaskAsync(departmentB, locked: true);

        await using var ctx = CreateContext();
        (await Sut(ctx).CanReadAttachmentsAsync(lockedTaskOfB, Caller(_adminOfA, departmentA.Code))).ShouldBeFalse();
    }

    [Fact]
    public async Task AdminOfOtherDepartment_CannotApproveReview()
    {
        var (departmentA, departmentB) = await SeedDepartmentsAsync(codeEqualsId: true);
        var taskOfB = await SeedTaskAsync(departmentB, locked: false);

        await using var ctx = CreateContext();
        (await Sut(ctx).CanApproveReviewAsync(taskOfB, Caller(_adminOfA, departmentA.Code))).ShouldBeFalse();
    }

    [Fact]
    public async Task AdminOfOtherDepartment_CannotSubmitForReview()
    {
        var (departmentA, departmentB) = await SeedDepartmentsAsync(codeEqualsId: true);
        var taskOfB = await SeedTaskAsync(departmentB, locked: false);

        await using var ctx = CreateContext();
        (await Sut(ctx).CanSubmitForReviewAsync(taskOfB, Caller(_adminOfA, departmentA.Code))).ShouldBeFalse();
    }

    // ---- Fixture ----

    private static AssignmentAuthorizationService Sut(RelayContext ctx)
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.PeopleRepository.Returns(new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance));
        return new AssignmentAuthorizationService(uow);
    }

    /// <summary>A signed-in user as the API sees them: identity GUID + the department-code locality claim.</summary>
    private static ClaimsPrincipal Caller(Guid guid, int departmentCode) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, guid.ToString("D")),
                new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, departmentCode.ToString()),
            ],
            authenticationType: "Test"));

    /// <summary>
    /// department A administered by <see cref="_adminOfA"/>, department B by <see cref="_adminOfB"/>.
    /// <paramref name="codeEqualsId"/> false = prod shape (codes far from any Id).
    /// </summary>
    private async Task<(Department A, Department B)> SeedDepartmentsAsync(bool codeEqualsId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var adminA = new Person { GUID = _adminOfA };
        var adminB = new Person { GUID = _adminOfB };
        ctx.People.AddRange(new Person { GUID = _creator }, adminA, adminB);

        var departmentA = new Department { Code = 1000, DepartmentName = "Department A", Abbreviation = "A", Admins = [adminA] };
        var departmentB = new Department { Code = 3266, DepartmentName = "Department B", Abbreviation = "B", Admins = [adminB] };
        ctx.Departments.AddRange(departmentA, departmentB);
        await ctx.SaveChangesAsync(ct);

        if (codeEqualsId)
        {
            departmentA.Code = departmentA.Id;
            departmentB.Code = departmentB.Id;
            await ctx.SaveChangesAsync(ct);
        }
        else
        {
            // Guard the premise: a prod-shaped code must not happen to be some department's Id.
            (await ctx.Departments.AnyAsync(u => u.Id == departmentA.Code || u.Id == departmentB.Code, ct)).ShouldBeFalse();
        }

        return (departmentA, departmentB);
    }

    private async Task<int> SeedTaskAsync(Department primary, bool locked)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var task = Assignment.Create(
            createdByGuid: _creator,
            name: "Task",
            description: string.Empty,
            year: 2026,
            level: 1,
            parentId: null,
            categoryId: null,
            dateStarted: new DateTime(2026, 1, 1),
            dateOfExpectedCompletion: new DateTime(2026, 12, 31),
            percentFinished: 0,
            dateCreated: new DateTime(2026, 1, 1));
        task.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        task.AssignCode($"{primary.Code} 26 001");
        task.SetPrimaryDepartment(primary.Id);
        if (locked)
            task.Lock(_creator, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));

        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(ct);
        return task.Id;
    }
}
