using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Reservations.Commands.CreateReservedNumber;
using Relay.Core.Features.Reservations.Exceptions;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Reservations;

/// <summary>a reservation cannot take a number a live task or another reservation holds.</summary>
public sealed class ReservationNumberTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _owner = Guid.NewGuid();
    private int _department;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 4400, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = _owner });
        await ctx.SaveChangesAsync(Ct);
        _department = department.Id;

        await AddTask("4400 26 005", "5");
        await AddTask("4400 26 007", "7", deleted: true);
    }

    private async Task AddTask(string code, string path, bool deleted = false)
    {
        await using var ctx = CreateContext();
        var task = Assignment.Create(_owner, "Task " + code, "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        task.AssignHierarchyPath(HierarchyId.Parse($"/{path}/"));
        task.AssignCode(code);
        task.SetPrimaryDepartment(_department);
        if (deleted)
            task.SoftDelete(DateTime.UtcNow);
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task A_number_a_live_task_holds_cannot_be_reserved()
    {
        await Should.ThrowAsync<ReservedNumberTakenException>(() => Reserve(5));

        await using var ctx = CreateContext();
        (await ctx.ReservedNumbers.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task The_same_number_cannot_be_reserved_twice()
    {
        await Reserve(6);

        await Should.ThrowAsync<ReservedNumberTakenException>(() => Reserve(6));

        await using var ctx = CreateContext();
        (await ctx.ReservedNumbers.CountAsync(r => r.Number == 6, Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task A_number_above_999_is_a_validation_error()
    {
        var result = await new CreateReservedNumberCommandValidator().ValidateAsync(Command(1000), Ct);

        result.IsValid.ShouldBeFalse();
        (await new CreateReservedNumberCommandValidator().ValidateAsync(Command(999), Ct)).IsValid.ShouldBeTrue();
        (await new CreateReservedNumberCommandValidator().ValidateAsync(Command(0), Ct)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task The_number_of_a_soft_deleted_task_can_be_reserved_again()
    {
        await Reserve(7);

        await using var ctx = CreateContext();
        (await ctx.ReservedNumbers.CountAsync(r => r.Number == 7, Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task The_database_refuses_a_duplicate_department_year_number()
    {
        await Reserve(8);
        await using var ctx = CreateContext();
        ctx.ReservedNumbers.Add(new ReservedNumber { ReservationId = Guid.NewGuid(), DepartmentId = _department, Year = 2026, Number = 8, OwnerId = _owner });

        await Should.ThrowAsync<DbUpdateException>(() => ctx.SaveChangesAsync(Ct));
    }

    private CreateReservedNumberCommand Command(short number)
        => new(number, _department, null, _owner.ToString(), "test", 2026);

    private async Task Reserve(short number)
    {
        await using var ctx = CreateContext();
        await new CreateReservedNumberHandler(Uow(ctx)).Handle(Command(number), Ct);
    }

    private static UnitOfWork Uow(RelayContext ctx) => new(
        ctx,
        new AssignmentRepository(ctx),
        Substitute.For<IAttachmentsRepository>(),
        Substitute.For<ICategoriesRepository>(),
        new SectionsRepository(ctx),
        Substitute.For<ICommentsRepo>(),
        Substitute.For<IPositionsRepository>(),
        new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance),
        new ReservationsRepository(ctx),
        new TagRepository(ctx),
        new DepartmentsRepository(ctx),
        Substitute.For<INotificationSettingsRepository>(),
        Substitute.For<INotificationRepository>(),
        Substitute.For<IProfilePhotoRepository>());
}
