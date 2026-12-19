using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Validation;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// Creating a shared task, against SQL Server:
/// <list type="bullet">
/// <item>The tech lead's crash: a reservation that exists only in the creator's department, used for a
/// task shared with another department, used to 500 (the same number was looked up in every department).</item>
/// <item>A shared task may be auto-numbered from the creator's (primary) department.</item>
/// <item>A reservation must be the primary department's own, free, of that year; every section must belong
/// to one of the task's departments.</item>
/// </list>
/// </summary>
public sealed class SharedCreateTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();

    private int _departmentA, _departmentB, _sectionA, _sectionB, _sectionC;
    private Guid _reservationA, _reservationB, _reservationUsed;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var a = new Department { Code = 1000, DepartmentName = "Department A", Abbreviation = "A" };
        var b = new Department { Code = 1266, DepartmentName = "Department B", Abbreviation = "B" };
        var c = new Department { Code = 2000, DepartmentName = "Department C", Abbreviation = "C" };
        ctx.Departments.AddRange(a, b, c);
        var creator = new Person { GUID = _creator, Department = a };
        ctx.People.AddRange(creator, new Person { GUID = _solver });
        var sections = new[] { new Section { Department = a, Name = "Accounting" }, new Section { Department = b, Name = "Odbor" }, new Section { Department = c, Name = "Jinde" } };
        ctx.Sections.AddRange(sections);
        await ctx.SaveChangesAsync(ct);

        var reservations = new[]
        {
            new ReservedNumber { ReservationId = Guid.NewGuid(), DepartmentId = a.Id, Number = 999, Year = 2026, OwnerId = _creator },
            new ReservedNumber { ReservationId = Guid.NewGuid(), DepartmentId = b.Id, Number = 998, Year = 2026, OwnerId = _creator },
            new ReservedNumber { ReservationId = Guid.NewGuid(), DepartmentId = a.Id, Number = 997, Year = 2026, OwnerId = _creator },
        };
        ctx.ReservedNumbers.AddRange(reservations);
        await ctx.SaveChangesAsync(ct);

        (_departmentA, _departmentB) = (a.Id, b.Id);
        (_sectionA, _sectionB, _sectionC) = (sections[0].Id, sections[1].Id, sections[2].Id);
        (_reservationA, _reservationB, _reservationUsed) =
            (reservations[0].ReservationId, reservations[1].ReservationId, reservations[2].ReservationId);
    }

    [Fact]
    public async Task A_shared_task_takes_a_reservation_that_only_the_primary_Department_has()
    {
        var ct = TestContext.Current.CancellationToken;
        var command = Create(reservation: _reservationA, sections: [_sectionA, _sectionB]);

        await using (var ctx = CreateContext())
            (await Validate(ctx, command)).ShouldBeEmpty();

        int id;
        await using (var ctx = CreateContext())
            id = (await Handler(ctx).Handle(command, ct)).Id;

        await using var check = CreateContext();
        var created = await check.Assignments.Include(x => x.AssignmentDepartments).SingleAsync(x => x.Id == id, ct);
        created.Code.ShouldBe("1000 26 999");
        created.PrimaryDepartmentId.ShouldBe(_departmentA);
        created.AssignmentDepartments.Select(u => u.DepartmentId).ShouldBe([_departmentA, _departmentB], ignoreOrder: true);
        (await check.ReservedNumbers.SingleAsync(r => r.ReservationId == _reservationA, ct)).AssignmentId.ShouldBe(id);
        (await check.ReservedNumbers.SingleAsync(r => r.ReservationId == _reservationB, ct)).AssignmentId.ShouldBeNull();
    }

    [Fact]
    public async Task A_shared_task_may_be_numbered_automatically_from_the_primary_Department()
    {
        var ct = TestContext.Current.CancellationToken;
        int id;
        await using (var ctx = CreateContext())
            id = (await Handler(ctx).Handle(Create(reservation: null, sections: [_sectionA]), ct)).Id;

        await using var check = CreateContext();
        (await check.Assignments.SingleAsync(x => x.Id == id, ct)).Code.ShouldBe("1000 26 001");
    }

    [Fact]
    public async Task A_create_cannot_choose_its_code()
    {
        var ct = TestContext.Current.CancellationToken;
        // An old client that still sends "code": the field no longer exists, so it is ignored.
        var request = System.Text.Json.JsonSerializer.Deserialize<CreateAssignmentRequest>(
            $$"""{"code":"EVIL","name":"Own number","year":2026,"dateStarted":"{{DateTime.Today:O}}","dateOfExpectedCompletion":"{{DateTime.Today.AddDays(30):O}}","sectionIds":[{{_sectionA}}],"solverGuids":["{{_solver}}"],"departmentIds":[{{_departmentA}}]}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        int first, second;
        await using (var ctx = CreateContext())
            first = (await Handler(ctx).Handle(new CreateAssignmentCommand(request, _creator.ToString(), false, 0), ct)).Id;
        await using (var ctx = CreateContext())
            second = (await Handler(ctx).Handle(new CreateAssignmentCommand(request, _creator.ToString(), false, 0), ct)).Id;

        await using var check = CreateContext();
        (await check.Assignments.SingleAsync(x => x.Id == first, ct)).Code.ShouldBe("1000 26 001");
        (await check.Assignments.SingleAsync(x => x.Id == second, ct)).Code.ShouldBe("1000 26 002");
    }

    [Fact]
    public async Task A_reservation_must_be_the_primary_Departments_own_and_free()
    {
        await using var ctx = CreateContext();
        (await Validate(ctx, Create(reservation: _reservationB, sections: [_sectionA]))).ShouldContain(AssignmentRules.ReservationElsewhere);
        (await Validate(ctx, Create(reservation: Guid.NewGuid(), sections: [_sectionA]))).ShouldContain(AssignmentRules.ReservationMissing);
        (await Validate(ctx, Create(reservation: _reservationA, sections: [_sectionA], year: 2027))).ShouldContain(AssignmentRules.ReservationElsewhere);
    }

    [Fact]
    public async Task A_used_reservation_is_refused()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var ctx = CreateContext())
            await Handler(ctx).Handle(Create(reservation: _reservationUsed, sections: [_sectionA]), ct);

        await using var again = CreateContext();
        (await Validate(again, Create(reservation: _reservationUsed, sections: [_sectionA]))).ShouldContain(AssignmentRules.ReservationUsed);
    }

    [Fact]
    public async Task Sections_come_from_the_tasks_Departments()
    {
        await using var ctx = CreateContext();
        (await Validate(ctx, Create(reservation: null, sections: [_sectionB], shared: false))).ShouldContain(AssignmentRules.SectionOutsideDepartments);
        (await Validate(ctx, Create(reservation: null, sections: [_sectionA, _sectionC]))).ShouldContain(AssignmentRules.SectionOutsideDepartments);
        (await Validate(ctx, Create(reservation: null, sections: [_sectionA, 999_999]))).ShouldContain(AssignmentRules.SectionMissing);
        (await Validate(ctx, Create(reservation: null, sections: [_sectionB]))).ShouldBeEmpty();
    }

    private CreateAssignmentCommand Create(Guid? reservation, List<int> sections, bool shared = true, int year = 2026) => new(
        new CreateAssignmentRequest
        {
            Name = "Shared task",
            Year = year,
            DateStarted = DateTime.Today,
            DateOfExpectedCompletion = DateTime.Today.AddDays(30),
            SectionIds = sections,
            SolverGuids = [_solver.ToString()],
            DepartmentIds = shared ? [_departmentA, _departmentB] : [_departmentA],
            ReservedNumberGuid = reservation?.ToString(),
        },
        _creator.ToString(), IsAdmin: false, AllowBackdatedTaskDays: 0);

    private static async Task<IEnumerable<string>> Validate(RelayContext ctx, CreateAssignmentCommand command)
        => (await new CreateAssignmentCommandValidator(Uow(ctx), AllVisible()).ValidateAsync(command, TestContext.Current.CancellationToken))
            .Errors.Select(e => e.ErrorMessage);

    private static CreateAssignmentHandler Handler(RelayContext ctx)
    {
        var uow = Uow(ctx);
        return new CreateAssignmentHandler(uow, new AssignmentDomainService(uow), Substitute.For<ICurrentUserAccessor>(), Substitute.For<IAuditContext>());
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

    // The validator also hides parents the caller cannot open (SEC-12); these tests are not about that.
    private static Relay.Core.Features.Assignments.Authorization.IAssignmentVisibilityResolver AllVisible()
    {
        var visibility = NSubstitute.Substitute.For<Relay.Core.Features.Assignments.Authorization.IAssignmentVisibilityResolver>();
        visibility.IsVisibleAsync(NSubstitute.Arg.Any<int>(), NSubstitute.Arg.Any<CancellationToken>()).Returns(true);
        return visibility;
    }
}
