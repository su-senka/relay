using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Validation;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>DATA-07: a task's category belongs to one of the task's departments.</summary>
public sealed class CategoryDepartmentTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private int _departmentA, _departmentB, _departmentC, _sectionA, _ownCategory, _sharedCategory, _foreignCategory, _taskId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var a = new Department { Code = 1000, DepartmentName = "A", Abbreviation = "A" };
        var b = new Department { Code = 1266, DepartmentName = "B", Abbreviation = "B" };
        var c = new Department { Code = 2000, DepartmentName = "C", Abbreviation = "C" };
        ctx.Departments.AddRange(a, b, c);
        ctx.People.AddRange(new Person { GUID = _creator, Department = a }, new Person { GUID = _solver });
        var section = new Section { Department = a, Name = "Accounting" };
        ctx.Sections.Add(section);
        var own = new Category { Department = a, Name = "Own" };
        var shared = new Category { Department = b, Name = "Shared" };
        var foreign = new Category { Department = c, Name = "Other" };
        ctx.Categories.AddRange(own, shared, foreign);
        await ctx.SaveChangesAsync(Ct);

        var task = Assignment.Create(_creator, "Task", "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _creator);
        task.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        task.AssignCode("1000 26 001");
        task.SetPrimaryDepartment(a.Id);
        task.AddDepartment(b.Id);
        task.AddSection(section);
        task.AssignPerson(_solver, Relay.Core.Domain.Enums.Relationship.Solver, "Solver");
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(Ct);

        (_departmentA, _departmentB, _departmentC, _sectionA) = (a.Id, b.Id, c.Id, section.Id);
        (_ownCategory, _sharedCategory, _foreignCategory, _taskId) = (own.Id, shared.Id, foreign.Id, task.Id);
    }

    [Fact]
    public async Task Create_takes_a_category_of_the_tasks_departments_only()
    {
        (await Validate(Create(null))).ShouldBeEmpty();
        (await Validate(Create(_ownCategory))).ShouldBeEmpty();
        (await Validate(Create(_sharedCategory))).ShouldBeEmpty();
        (await Validate(Create(_foreignCategory))).ShouldBe([AssignmentRules.CategoryOutsideDepartments]);
        (await Validate(Create(999_999))).ShouldBe([AssignmentRules.CategoryMissing]);
    }

    [Fact]
    public async Task Inline_edit_refuses_a_category_of_another_department_and_leaves_the_task_alone()
    {
        var refused = await Should.ThrowAsync<ValidationException>(() => Patch(null, _foreignCategory));

        refused.Errors.Single().PropertyName.ShouldBe("categoryId");
        refused.Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.CategoryOutsideDepartments);
        (await Should.ThrowAsync<ValidationException>(() => Patch(null, 999_999)))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.CategoryMissing);
        (await LoadCategoryId()).ShouldBeNull();
    }

    [Fact]
    public async Task Inline_edit_takes_a_category_of_a_department_the_task_is_shared_into_and_may_clear_it()
    {
        await Patch(null, _sharedCategory);
        (await LoadCategoryId()).ShouldBe(_sharedCategory);

        await Patch(_sharedCategory, _ownCategory);
        (await LoadCategoryId()).ShouldBe(_ownCategory);

        await Patch(_ownCategory, null);
        (await LoadCategoryId()).ShouldBeNull();
    }

    private Task<byte[]> Patch(int? from, int? to)
        => InlineEdits.SendAsync(Fixture.ConnectionString, _creator,
            new PatchAssignmentCommand(_taskId, new PatchAssignmentRequest { CategoryId = new(from, to) }), 300);

    private async Task<int?> LoadCategoryId()
    {
        await using var read = CreateContext();
        return (await read.Assignments.AsNoTracking().SingleAsync(a => a.Id == _taskId, Ct)).CategoryId;
    }

    private CreateAssignmentCommand Create(int? categoryId) => new(
        new CreateAssignmentRequest
        {
            Name = "Task",
            Year = 2026,
            DateStarted = DateTime.Today,
            DateOfExpectedCompletion = DateTime.Today.AddDays(30),
            SectionIds = [_sectionA],
            SolverGuids = [_solver.ToString()],
            DepartmentIds = [_departmentA, _departmentB],
            CategoryId = categoryId,
        },
        _creator.ToString(), IsAdmin: false, AllowBackdatedTaskDays: 0);

    private async Task<List<string>> Validate(CreateAssignmentCommand command)
    {
        await using var ctx = CreateContext();
        var visibility = Substitute.For<IAssignmentVisibilityResolver>();
        visibility.IsVisibleAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        return (await new CreateAssignmentCommandValidator(Uow(ctx), visibility).ValidateAsync(command, Ct))
            .Errors.Select(e => e.ErrorMessage).ToList();
    }

    private static UnitOfWork Uow(RelayContext ctx) => new(
        ctx,
        new AssignmentRepository(ctx),
        Substitute.For<IAttachmentsRepository>(),
        new CategoriesRepository(ctx),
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
