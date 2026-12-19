using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Categories.Commands.DeleteCategory;
using Relay.Core.Features.Positions.Commands.DeletePosition;
using Relay.Core.Features.Reservations.Commands.UpdateReservedNumber;
using Relay.Core.Features.Departments.Authorization;
using Relay.Core.Features.Departments.Commands.UpdateDepartment;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Admin;

/// <summary>
/// Admin edits, against SQL Server with real repositories: a category or
/// function goes only while no task in any year uses it; a free reservation can change hands, a
/// used one can't; a department's rename and admin set are saved together, and only by a super-admin.
/// </summary>
public sealed class AdminEditTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _jordan = Guid.NewGuid();
    private readonly Guid _sam = Guid.NewGuid();
    private int _departmentId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 5201, DepartmentName = "Staff", Abbreviation = "STF", Configuration = new Configuration() };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _creator }, new Person { GUID = _jordan }, new Person { GUID = _sam });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _departmentId = department.Id;
    }

    // ---- Category ----

    [Fact]
    public async Task An_unused_category_is_deleted()
    {
        var id = await SeedCategoryAsync();

        await using (var ctx = CreateContext())
            await new DeleteCategoryHandler(Uow(ctx)).Handle(new DeleteCategoryCommand(id), Ct);

        await using var check = CreateContext();
        (await check.Categories.AnyAsync(c => c.Id == id, Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_category_a_past_years_task_uses_is_refused_and_kept()
    {
        var id = await SeedCategoryAsync();
        await SeedTaskAsync(year: 2019, categoryId: id);

        await using (var ctx = CreateContext())
            await Should.ThrowAsync<LookupInUseException>(() => new DeleteCategoryHandler(Uow(ctx)).Handle(new DeleteCategoryCommand(id), Ct));

        await using var check = CreateContext();
        (await check.Categories.AnyAsync(c => c.Id == id, Ct)).ShouldBeTrue();
    }

    // ---- Funkce ----

    [Fact]
    public async Task An_unused_function_is_deleted()
    {
        var id = await SeedFunctionAsync();

        await using (var ctx = CreateContext())
            await new DeletePositionHandler(Uow(ctx)).Handle(new DeletePositionCommand(id), Ct);

        await using var check = CreateContext();
        (await check.Positions.AnyAsync(f => f.Id == id, Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_function_a_task_uses_is_refused_and_kept()
    {
        var id = await SeedFunctionAsync();
        await SeedTaskAsync(year: 2026, positionId: id);

        await using (var ctx = CreateContext())
            await Should.ThrowAsync<LookupInUseException>(() =>
                new DeletePositionHandler(Uow(ctx)).Handle(new DeletePositionCommand(id), Ct));

        await using var check = CreateContext();
        (await check.Positions.AnyAsync(f => f.Id == id, Ct)).ShouldBeTrue();
    }

    // ---- Rezervace ----

    [Fact]
    public async Task A_free_reservation_changes_owner_and_note()
    {
        var guid = await SeedReservationAsync(assignmentId: null);

        await using (var ctx = CreateContext())
            await new UpdateReservedNumberHandler(Uow(ctx)).Handle(new UpdateReservedNumberCommand(guid, _sam.ToString(), " drill "), Ct);

        await using var check = CreateContext();
        var r = await check.ReservedNumbers.SingleAsync(x => x.ReservationId == guid, Ct);
        r.OwnerId.ShouldBe(_sam);
        r.Note.ShouldBe("drill");
        r.Number.ShouldBe((short)7);
    }

    [Fact]
    public async Task A_used_reservation_is_refused()
    {
        var taskId = await SeedTaskAsync(year: 2026);
        var guid = await SeedReservationAsync(assignmentId: taskId);

        await using (var ctx = CreateContext())
            await Should.ThrowAsync<ReservationUsedException>(() =>
                new UpdateReservedNumberHandler(Uow(ctx)).Handle(new UpdateReservedNumberCommand(guid, _sam.ToString(), "x"), Ct));

        await using var check = CreateContext();
        (await check.ReservedNumbers.SingleAsync(x => x.ReservationId == guid, Ct)).OwnerId.ShouldBe(_jordan);
    }

    // ---- Departments ----

    [Fact]
    public async Task A_department_is_renamed_and_its_admins_replaced_in_one_save_and_the_code_stays()
    {
        await using (var ctx = CreateContext())
        {
            var department = await ctx.Departments.Include(u => u.Admins).SingleAsync(u => u.Id == _departmentId, Ct);
            department.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _jordan, Ct));
            await ctx.SaveChangesAsync(Ct);
        }
        var newcomer = Guid.NewGuid();

        await using (var ctx = CreateContext())
            await new UpdateDepartmentHandler(Uow(ctx), NullLogger<UpdateDepartmentHandler>.Instance)
                .Handle(new UpdateDepartmentCommand(_departmentId, " Finance ", " FIN ", [_sam.ToString(), newcomer.ToString()]), Ct);

        await using var check = CreateContext();
        var saved = await check.Departments.Include(u => u.Admins).SingleAsync(u => u.Id == _departmentId, Ct);
        saved.DepartmentName.ShouldBe("Finance");
        saved.Abbreviation.ShouldBe("FIN");
        saved.Code.ShouldBe(5201);
        saved.Admins.Select(a => a.GUID).OrderBy(g => g).ShouldBe(new[] { _sam, newcomer }.OrderBy(g => g));
    }

    [Fact]
    public async Task Only_a_super_admin_may_edit_a_department()
    {
        var command = new UpdateDepartmentCommand(_departmentId, "X", "X", []);

        (await new UpdateDepartmentAuthorizer(Principal(superAdmin: false)).AuthorizeAsync(command, Ct)).IsAuthorized.ShouldBeFalse();
        (await new UpdateDepartmentAuthorizer(Principal(superAdmin: true)).AuthorizeAsync(command, Ct)).IsAuthorized.ShouldBeTrue();
    }

    // ---- helpers ----

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ICurrentUserPrincipal Principal(bool superAdmin)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) };
        if (superAdmin) claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        var p = Substitute.For<ICurrentUserPrincipal>();
        p.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
        return p;
    }

    private async Task<int> SeedCategoryAsync()
    {
        await using var ctx = CreateContext();
        var c = new Category { DepartmentId = _departmentId, Name = "Budgeting" };
        ctx.Categories.Add(c);
        await ctx.SaveChangesAsync(Ct);
        return c.Id;
    }

    private async Task<int> SeedFunctionAsync()
    {
        await using var ctx = CreateContext();
        var f = new Position { DepartmentId = _departmentId, ManagerGuid = _jordan, Abbreviation = "CFO", PositionName = "Chief Financial Officer" };
        ctx.Positions.Add(f);
        await ctx.SaveChangesAsync(Ct);
        return f.Id;
    }

    private async Task<Guid> SeedReservationAsync(int? assignmentId)
    {
        await using var ctx = CreateContext();
        var r = new ReservedNumber { ReservationId = Guid.NewGuid(), DepartmentId = _departmentId, OwnerId = _jordan, Number = 7, Year = 2026, AssignmentId = assignmentId };
        ctx.ReservedNumbers.Add(r);
        await ctx.SaveChangesAsync(Ct);
        return r.ReservationId;
    }

    private int _taskNo;

    private async Task<int> SeedTaskAsync(int year, int? categoryId = null, int? positionId = null)
    {
        await using var ctx = CreateContext();
        var task = Assignment.Create(
            createdByGuid: _creator,
            name: "Task",
            description: string.Empty,
            year: year,
            level: 1,
            parentId: null,
            categoryId: categoryId,
            dateStarted: new DateTime(year, 1, 1),
            dateOfExpectedCompletion: new DateTime(year, 12, 31),
            percentFinished: 0,
            dateCreated: new DateTime(year, 1, 1));
        var n = ++_taskNo;
        task.AssignHierarchyPath(HierarchyId.Parse($"/{n}/"));
        task.AssignCode($"5201 {year % 100:00} {n:000}");
        task.SetPrimaryDepartment(_departmentId);
        if (positionId is not null)
            task.SetPosition(positionId);
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(Ct);
        return task.Id;
    }

    private static UnitOfWork Uow(RelayContext ctx) => new(
        ctx,
        Substitute.For<IAssignmentRepository>(),
        Substitute.For<IAttachmentsRepository>(),
        new CategoriesRepository(ctx),
        Substitute.For<ISectionsRepository>(),
        Substitute.For<ICommentsRepo>(),
        new PositionsRepository(ctx),
        new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance),
        new ReservationsRepository(ctx),
        Substitute.For<ITagRepository>(),
        new DepartmentsRepository(ctx),
        Substitute.For<INotificationSettingsRepository>(),
        Substitute.For<INotificationRepository>(),
        Substitute.For<IProfilePhotoRepository>());
}
