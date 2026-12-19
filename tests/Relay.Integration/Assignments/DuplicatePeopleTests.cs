using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Validation;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>DATA-06: a person counts once per role; duplicates cannot remove the only Solver.</summary>
public sealed class DuplicatePeopleTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private readonly Guid _coworker = Guid.NewGuid();
    private int _department, _section;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 1000, DepartmentName = "A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _creator, Department = department }, new Person { GUID = _solver }, new Person { GUID = _coworker });
        var section = new Section { Department = department, Name = "Accounting" };
        ctx.Sections.Add(section);
        await ctx.SaveChangesAsync(Ct);
        (_department, _section) = (department.Id, section.Id);
    }

    [Fact]
    public async Task Create_with_repeated_guids_stores_one_row_per_person_and_role()
    {
        var command = new CreateAssignmentCommand(
            new CreateAssignmentRequest
            {
                Name = "Duplicity",
                Year = 2026,
                DateStarted = DateTime.Today,
                DateOfExpectedCompletion = DateTime.Today.AddDays(30),
                SectionIds = [_section],
                SolverGuids = [_solver.ToString(), _solver.ToString().ToUpperInvariant()],
                CoworkersGuids = [_coworker.ToString(), _coworker.ToString().ToUpperInvariant()],
                DepartmentIds = [_department],
            },
            _creator.ToString(), IsAdmin: false, AllowBackdatedTaskDays: 0);

        await using (var ctx = CreateContext())
        {
            var visibility = Substitute.For<Relay.Core.Features.Assignments.Authorization.IAssignmentVisibilityResolver>();
            visibility.IsVisibleAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
            (await new CreateAssignmentCommandValidator(Uow(ctx), visibility).ValidateAsync(command, Ct)).Errors.ShouldBeEmpty();
        }

        int id;
        await using (var ctx = CreateContext())
        {
            var uow = Uow(ctx);
            id = (await new CreateAssignmentHandler(uow, new AssignmentDomainService(uow),
                Substitute.For<ICurrentUserAccessor>(), Substitute.For<IAuditContext>()).Handle(command, Ct)).Id;
        }

        await using var check = CreateContext();
        var people = await check.AssignmentPeople.Where(p => p.AssignmentId == id).ToListAsync(Ct);
        people.Count(p => p.Relationship == Relationship.Solver && p.PersonGuid == _solver).ShouldBe(1);
        people.Count(p => p.Relationship == Relationship.Coworker && p.PersonGuid == _coworker).ShouldBe(1);
    }

    [Fact]
    public async Task Two_rows_for_one_Solver_do_not_let_the_only_Solver_be_removed()
    {
        int id;
        await using (var ctx = CreateContext())
        {
            var task = Assignment.Create(_creator, "Task", "", 2026, 0, null, null,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _creator);
            task.AssignHierarchyPath(HierarchyId.Parse("/1/"));
            task.AssignCode("1000 26 001");
            task.SetPrimaryDepartment(_department);
            ctx.Assignments.Add(task);
            await ctx.SaveChangesAsync(Ct);
            ctx.AssignmentPeople.AddRange(
                new AssignmentPerson { AssignmentId = task.Id, PersonGuid = _solver, Relationship = Relationship.Solver },
                new AssignmentPerson { AssignmentId = task.Id, PersonGuid = _solver, Relationship = Relationship.Solver });
            await ctx.SaveChangesAsync(Ct);
            id = task.Id;
        }

        var refused = await Should.ThrowAsync<ValidationException>(() => InlineEdits.SendAsync(
            Fixture.ConnectionString, _creator, new RemoveAssignmentPersonCommand(id, _solver, Relationship.Solver), 300));

        refused.Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.SolverRequired);
        await using var check = CreateContext();
        (await check.AssignmentPeople.CountAsync(p => p.AssignmentId == id && p.Relationship == Relationship.Solver, Ct)).ShouldBe(2);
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
