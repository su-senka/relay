using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Commands.DeleteAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// delete soft-deletes the task and its whole subtree in one
/// transaction. Rows stay, the number and the reservations are freed.
/// </summary>
public sealed class DeleteAssignmentTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _reservation = Guid.NewGuid();
    private int _department, _p, _c, _g, _d;

    // P (/1/, 75 %) ── C (/1/1/, 50 %) ── G (/1/1/1/, 50 %)
    //               └─ D (/1/2/, 100 %)
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = _owner });
        await ctx.SaveChangesAsync(ct);
        _department = department.Id;

        var p = Node(null, "/1/", "7 26 001", 75);
        ctx.Assignments.Add(p);
        await ctx.SaveChangesAsync(ct);
        var c = Node(p.Id, "/1/1/", "7 26 001 01", 50);
        var d = Node(p.Id, "/1/2/", "7 26 001 02", 100);
        ctx.Assignments.AddRange(c, d);
        await ctx.SaveChangesAsync(ct);
        var g = Node(c.Id, "/1/1/1/", "7 26 001 01 01", 50);
        ctx.Assignments.Add(g);
        ctx.ReservedNumbers.Add(new ReservedNumber
        {
            ReservationId = _reservation, DepartmentId = _department, OwnerId = _owner, Number = 5, Year = 2026, AssignmentId = p.Id,
        });
        await ctx.SaveChangesAsync(ct);
        (_p, _c, _d, _g) = (p.Id, c.Id, d.Id, g.Id);
    }

    [Fact]
    public async Task Deleting_a_parent_soft_deletes_the_whole_subtree()
    {
        await Delete(_p);

        await using var ctx = CreateContext();
        var rows = await ctx.Assignments.IgnoreQueryFilters().ToListAsync(TestContext.Current.CancellationToken);
        rows.Count.ShouldBe(4, "rows stay");
        rows.ShouldAllBe(r => r.DeletedAtUtc != null);

        var repo = new AssignmentRepository(ctx);
        foreach (var id in new[] { _p, _c, _g, _d })
            await Should.ThrowAsync<KeyNotFoundException>(() => repo.GetByIdAsync(id));
    }

    [Fact]
    public async Task A_reservation_used_by_the_task_is_freed()
    {
        await Delete(_p);

        await using var ctx = CreateContext();
        (await ctx.ReservedNumbers.SingleAsync(r => r.ReservationId == _reservation, TestContext.Current.CancellationToken))
            .AssignmentId.ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_sub_task_recomputes_the_parents_progress()
    {
        await Delete(_c);

        await using var ctx = CreateContext();
        var ct = TestContext.Current.CancellationToken;
        (await ctx.Assignments.SingleAsync(a => a.Id == _p, ct)).PercentFinished.ShouldBe(100);
        (await ctx.Assignments.IgnoreQueryFilters().SingleAsync(a => a.Id == _g, ct)).DeletedAtUtc.ShouldNotBeNull("the grandchild goes with it");
    }

    [Fact]
    public async Task A_new_top_level_task_can_take_the_number_of_a_deleted_one()
    {
        await Delete(_p);

        await using var ctx = CreateContext();
        (await new AssignmentRepository(ctx).GetFirstUnusedPrimaryNumberAsync(2026, _department)).ShouldBe(1);

        var again = Node(null, "/2/", "7 26 001", 0);
        ctx.Assignments.Add(again);
        await Should.NotThrowAsync(() => ctx.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_delete_preview_counts_the_sub_tasks_that_go_along_but_not_the_selection_itself()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var ct = TestContext.Current.CancellationToken;

        (await repo.CountLiveDescendantsAsync([_p], ct)).ShouldBe(3, "C, G and D");
        (await repo.CountLiveDescendantsAsync([_p, _c], ct)).ShouldBe(2, "D and G; C is selected itself");
        (await repo.CountLiveDescendantsAsync([_d], ct)).ShouldBe(0);
    }

    private async Task Delete(int id)
    {
        await using var ctx = CreateContext();
        var uow = new UnitOfWork(ctx,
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
        await new DeleteAssignmentHandler(uow, new AssignmentDomainService(uow), Substitute.For<IAuditContext>())
            .Handle(new DeleteAssignmentCommand(id), TestContext.Current.CancellationToken);
    }

    private Assignment Node(int? parentId, string path, string code, int percent)
    {
        var a = Assignment.Create(_owner, "Task", "", 2026, parentId is null ? 1 : 2, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), percent, DateTime.UtcNow, responsibleGuid: _owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        return a;
    }
}
