using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Commands.CopyToNextYear;
using Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

public sealed class AssignmentTransferTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _author = Guid.NewGuid();
    private readonly AuditContext _auditContext = new();
    private int _department;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 5, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = _author });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _department = department.Id;
    }

    /// <summary>A context that writes history, as the API's does.</summary>
    private RelayContext CreateAuditingContext()
    {
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(_author);
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(new AuditSaveChangesInterceptor(currentUser, _auditContext))
            .Options;
        return new RelayContext(options);
    }

    private CopyToNextYearHandler BuildHandler(RelayContext ctx)
    {
        var uow = new UnitOfWork(
            ctx,
            new AssignmentRepository(ctx),
            Substitute.For<IAttachmentsRepository>(),
            Substitute.For<ICategoriesRepository>(),
            Substitute.For<ISectionsRepository>(),
            Substitute.For<ICommentsRepo>(),
            Substitute.For<IPositionsRepository>(),
            new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance),
            new ReservationsRepository(ctx),
            Substitute.For<ITagRepository>(),
            new DepartmentsRepository(ctx),
            Substitute.For<INotificationSettingsRepository>(),
            Substitute.For<INotificationRepository>(),
            Substitute.For<IProfilePhotoRepository>());

        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(_author);
        return new CopyToNextYearHandler(uow, new AssignmentDomainService(uow), currentUser, _auditContext);
    }

    private async Task<Assignment> SeedAsync(string name, int? parentId, string path, string code, int year = 2026)
    {
        await using var ctx = CreateContext();
        var a = Assignment.Create(_author, name, "", year, path.Count(c => c == '/') - 1, parentId, null,
            new DateTime(year, 1, 1), new DateTime(year, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _author);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        a.AddDepartment(_department);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        return a;
    }

    private static AssignmentTransferItem Item(int id, params int[] children) => new()
    {
        Id = id,
        ChildrenToTransfer = [.. children.Select(c => new AssignmentTransferItem { Id = c })],
    };

    private async Task<TransferResult> TransferAsync(bool force, params AssignmentTransferItem[] items)
    {
        await using var ctx = CreateAuditingContext();
        return await BuildHandler(ctx).Handle(
            new CopyToNextYearCommand(new TransferAssignmentDto { AuthorGuid = _author, AssignmentsTransferDataBo = items }, force),
            TestContext.Current.CancellationToken);
    }

    private async Task<Assignment> CopyOfAsync(int originId)
    {
        await using var ctx = CreateContext();
        return await ctx.Assignments.SingleAsync(a => a.TransferedFromId == originId, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Execute_TransfersFullSubtree_PreservingNumbersIntoNextYear()
    {
        var root = await SeedAsync("Root", null, "/1/", "5 26 005");
        var child = await SeedAsync("Child", root.Id, "/1/1/", "5 26 005 003");

        var result = await TransferAsync(true, Item(root.Id, child.Id));

        result.Executed.ShouldBeTrue();
        result.Notices.ShouldBeEmpty();
        result.Transferred.Count.ShouldBe(2);

        var newRoot = await CopyOfAsync(root.Id);
        newRoot.Code.ShouldBe("5 27 005");
        newRoot.Year.ShouldBe(2027);
        newRoot.ParentId.ShouldBeNull();
        var newChild = await CopyOfAsync(child.Id);
        newChild.Code.ShouldBe("5 27 005 003");
        newChild.ParentId.ShouldBe(newRoot.Id);

        // The number did not change, so the history has nothing to say about it.
        await using var read = CreateContext();
        (await read.ChangeLog.AnyAsync(e => e.Kind == AssignmentChangeKind.TransferredIn, TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Check_lists_the_renumbering_and_writes_nothing()
    {
        var root = await SeedAsync("Root", null, "/1/", "5 26 005");
        var child = await SeedAsync("Child", root.Id, "/1/1/", "5 26 005 003");
        var existing = await SeedAsync("Already there", null, "/2/", "5 27 005", year: 2027);

        var check = await TransferAsync(false, Item(root.Id, child.Id));

        check.Executed.ShouldBeFalse();
        check.Transferred.ShouldBeEmpty();
        check.Notices.ShouldBe([
            new TransferNotice(root.Id, "5 26 005", "5 27 001", TransferNoticeKind.Renumbered),
            new TransferNotice(child.Id, "5 26 005 003", "5 27 001 003", TransferNoticeKind.Renumbered),
        ]);

        await using var verify = CreateContext();
        (await verify.Assignments.Where(a => a.Year == 2027).Select(a => a.Id).ToListAsync(TestContext.Current.CancellationToken))
            .ShouldBe([existing.Id]);
    }

    [Fact]
    public async Task A_taken_number_renumbers_the_moved_task_and_its_sub_tasks_follow()
    {
        var root = await SeedAsync("Root", null, "/1/", "5 26 013");
        var child = await SeedAsync("Child", root.Id, "/1/1/", "5 26 013 001");
        // Made by hand in the new year, with a sub-task of the same number.
        var manual = await SeedAsync("Manual", null, "/2/", "5 27 013", year: 2027);
        var manualChild = await SeedAsync("Manual sub-task", manual.Id, "/2/1/", "5 27 013 001", year: 2027);
        await SeedAsync("Next", null, "/3/", "5 27 001", year: 2027);

        var result = await TransferAsync(true, Item(root.Id, child.Id));

        result.Executed.ShouldBeTrue();
        var newRoot = await CopyOfAsync(root.Id);
        newRoot.Code.ShouldBe("5 27 002");
        var newChild = await CopyOfAsync(child.Id);
        newChild.Code.ShouldBe("5 27 002 001");
        newChild.ParentId.ShouldBe(newRoot.Id);

        // Nothing is overwritten.
        await using var read = CreateContext();
        (await read.Assignments.SingleAsync(a => a.Id == manual.Id, TestContext.Current.CancellationToken)).Code.ShouldBe("5 27 013");
        (await read.Assignments.SingleAsync(a => a.Id == manualChild.Id, TestContext.Current.CancellationToken)).Code.ShouldBe("5 27 013 001");

        // "Carried over from 26 013 as 27 002" on each moved task whose number changed.
        var moved = await read.ChangeLog
            .Where(e => e.Kind == AssignmentChangeKind.TransferredIn)
            .ToListAsync(TestContext.Current.CancellationToken);
        var rootEntry = moved.Single(e => e.AssignmentId == newRoot.Id);
        var field = rootEntry.Fields.ShouldHaveSingleItem();
        (field.Field, field.From, field.To).ShouldBe((AuditFieldKeys.Code, "5 26 013", "5 27 002"));
        moved.Single(e => e.AssignmentId == newChild.Id).Fields.Single().To.ShouldBe("5 27 002 001");
    }

    [Fact]
    public async Task A_reserved_number_is_still_taken_by_the_moved_task()
    {
        var root = await SeedAsync("Root", null, "/1/", "5 26 013");
        await using (var ctx = CreateContext())
        {
            ctx.ReservedNumbers.Add(new ReservedNumber
            {
                ReservationId = Guid.NewGuid(), DepartmentId = _department, OwnerId = _author, Number = 13, Year = 2027,
            });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await TransferAsync(false, Item(root.Id))).Notices
            .ShouldBe([new TransferNotice(root.Id, "5 26 013", "5 27 013", TransferNoticeKind.Reservation)]);
        await TransferAsync(true, Item(root.Id));

        var copy = await CopyOfAsync(root.Id);
        copy.Code.ShouldBe("5 27 013");
        await using var read = CreateContext();
        (await read.ReservedNumbers.SingleAsync(TestContext.Current.CancellationToken)).AssignmentId.ShouldBe(copy.Id);
    }

    [Fact]
    public async Task Two_tasks_of_one_move_never_get_the_same_number()
    {
        // 26 002 is renumbered to the first free number, 001, which 26 001 would carry over too.
        var second = await SeedAsync("Second", null, "/1/", "5 26 002");
        var first = await SeedAsync("First", null, "/2/", "5 26 001");
        await SeedAsync("Manual", null, "/3/", "5 27 002", year: 2027);

        var check = await TransferAsync(false, Item(second.Id), Item(first.Id));
        check.Notices.Select(n => (n.OriginId, n.Code)).ShouldBe([(second.Id, "5 27 001"), (first.Id, "5 27 003")]);

        await TransferAsync(true, Item(second.Id), Item(first.Id));
        (await CopyOfAsync(second.Id)).Code.ShouldBe("5 27 001");
        (await CopyOfAsync(first.Id)).Code.ShouldBe("5 27 003");
    }

    [Fact]
    public async Task A_sub_task_left_behind_moves_later_under_its_parents_copy()
    {
        var root = await SeedAsync("Root", null, "/1/", "5 26 005");
        var kept = await SeedAsync("Left behind", root.Id, "/1/1/", "5 26 005 003");
        var clash = await SeedAsync("Also left behind", root.Id, "/1/2/", "5 26 005 004");
        var grandchild = await SeedAsync("Vnuk", clash.Id, "/1/2/1/", "5 26 005 004 001");
        await TransferAsync(true, Item(root.Id));
        var copy = await CopyOfAsync(root.Id);
        // Meanwhile someone adds 004 under the copy by hand.
        await SeedAsync("Manual", copy.Id, copy.HierarchyPath + "9/", "5 27 005 004", year: 2027);

        var result = await TransferAsync(true, Item(kept.Id), Item(clash.Id, grandchild.Id));

        result.Notices.ShouldBe([
            new TransferNotice(clash.Id, "5 26 005 004", "5 27 005 005", TransferNoticeKind.Renumbered),
            new TransferNotice(grandchild.Id, "5 26 005 004 001", "5 27 005 005 001", TransferNoticeKind.Renumbered),
        ]);
        var movedKept = await CopyOfAsync(kept.Id);
        (movedKept.Code, movedKept.ParentId).ShouldBe(("5 27 005 003", copy.Id));
        var movedClash = await CopyOfAsync(clash.Id);
        (movedClash.Code, movedClash.ParentId).ShouldBe(("5 27 005 005", copy.Id));
        (await CopyOfAsync(grandchild.Id)).ParentId.ShouldBe(movedClash.Id);

        // The copy records its new sub-tasks.
        await using var read = CreateContext();
        (await read.ChangeLog.CountAsync(e => e.AssignmentId == copy.Id && e.Kind == AssignmentChangeKind.SubAssignmentCreated,
            TestContext.Current.CancellationToken)).ShouldBe(2);
    }

    [Fact]
    public async Task A_sub_task_cannot_move_before_its_parent_or_twice()
    {
        var root = await SeedAsync("Root", null, "/1/", "5 26 005");
        var child = await SeedAsync("Child", root.Id, "/1/1/", "5 26 005 003");

        // Alone it would become a top-level task with a sub-task's number.
        await Should.ThrowAsync<TransferNotAllowedException>(() => TransferAsync(false, Item(child.Id)));

        await TransferAsync(true, Item(root.Id, child.Id));
        await Should.ThrowAsync<TransferNotAllowedException>(() => TransferAsync(false, Item(root.Id)));
        await Should.ThrowAsync<TransferNotAllowedException>(() => TransferAsync(true, Item(child.Id)));
    }

    [Fact]
    public async Task A_sub_task_cannot_move_when_its_parents_copy_is_deleted()
    {
        var root = await SeedAsync("Root", null, "/1/", "5 26 005");
        var child = await SeedAsync("Child", root.Id, "/1/1/", "5 26 005 003");
        await TransferAsync(true, Item(root.Id));
        await using (var ctx = CreateContext())
        {
            var copy = await ctx.Assignments.AsTracking().SingleAsync(a => a.TransferedFromId == root.Id, TestContext.Current.CancellationToken);
            copy.SoftDelete(DateTime.UtcNow);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await Should.ThrowAsync<TransferNotAllowedException>(() => TransferAsync(false, Item(child.Id)));
    }

    private async Task LinkAsync(int one, int other)
    {
        await using var ctx = CreateContext();
        ctx.AssignmentLinks.Add(AssignmentLink.Create(one, other, _author, DateTime.UtcNow));
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<(int, int)>> LinksAsync()
    {
        await using var ctx = CreateContext();
        return (await ctx.AssignmentLinks.Select(l => new { l.AssignmentAId, l.AssignmentBId })
                .ToListAsync(TestContext.Current.CancellationToken))
            .Select(l => (l.AssignmentAId, l.AssignmentBId)).ToList();
    }

    private static (int, int) Pair(int one, int other) => (Math.Min(one, other), Math.Max(one, other));

    [Fact]
    public async Task A_moved_task_keeps_its_links_to_the_old_year_tasks_and_both_histories_say_so()
    {
        var a = await SeedAsync("A", null, "/1/", "5 26 001");
        var b = await SeedAsync("B", null, "/2/", "5 26 002");
        var child = await SeedAsync("A1", a.Id, "/1/1/", "5 26 001 001");
        await LinkAsync(a.Id, b.Id);
        await LinkAsync(child.Id, b.Id);

        await TransferAsync(true, Item(a.Id, child.Id));

        var (aCopy, childCopy) = ((await CopyOfAsync(a.Id)).Id, (await CopyOfAsync(child.Id)).Id);
        (await LinksAsync()).ShouldBe(
            [Pair(a.Id, b.Id), Pair(child.Id, b.Id), Pair(aCopy, b.Id), Pair(childCopy, b.Id)], ignoreOrder: true);

        await using var read = CreateContext();
        var added = await read.ChangeLog.Where(e => e.Kind == AssignmentChangeKind.LinkAdded)
            .ToListAsync(TestContext.Current.CancellationToken);
        added.Select(e => e.AssignmentId).ShouldBe([aCopy, b.Id, childCopy, b.Id], ignoreOrder: true);
        added.ShouldAllBe(e => e.IsSystemGenerated);
        added.Where(e => e.AssignmentId == b.Id).Select(e => e.Fields.Single().ToLabel)
            .ShouldBe(["5 27 001 A", "5 27 001 001 A1"], ignoreOrder: true);
    }

    [Fact]
    public async Task Two_linked_tasks_moved_together_link_each_copy_to_the_other_original_never_to_each_other()
    {
        var a = await SeedAsync("A", null, "/1/", "5 26 001");
        var b = await SeedAsync("B", null, "/2/", "5 26 002");
        await LinkAsync(a.Id, b.Id);

        await TransferAsync(true, Item(a.Id), Item(b.Id));

        var (aCopy, bCopy) = ((await CopyOfAsync(a.Id)).Id, (await CopyOfAsync(b.Id)).Id);
        (await LinksAsync()).ShouldBe([Pair(a.Id, b.Id), Pair(aCopy, b.Id), Pair(bCopy, a.Id)], ignoreOrder: true);
    }

    [Fact]
    public async Task A_child_id_that_is_not_a_child_of_the_item_is_refused()
    {
        var a = await SeedAsync("A", null, "/1/", "5 26 001");
        var b = await SeedAsync("B", null, "/2/", "5 26 002");

        await Should.ThrowAsync<TransferNotAllowedException>(() => TransferAsync(true, Item(a.Id, b.Id)));

        await using var read = CreateContext();
        (await read.Assignments.AsNoTracking().SingleAsync(x => x.Id == b.Id, TestContext.Current.CancellationToken))
            .IsTransfered.ShouldBeFalse();
        (await read.Assignments.AnyAsync(x => x.Year == 2027, TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task An_already_transferred_child_is_refused()
    {
        var a = await SeedAsync("A", null, "/1/", "5 26 001");
        var c = await SeedAsync("C", a.Id, "/1/1/", "5 26 001 001");
        await using (var ctx = CreateContext())
        {
            var tracked = await ctx.Assignments.SingleAsync(x => x.Id == c.Id, TestContext.Current.CancellationToken);
            tracked.MarkTransferred();
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await Should.ThrowAsync<TransferNotAllowedException>(() => TransferAsync(true, Item(a.Id, c.Id)));

        await using var read = CreateContext();
        (await read.Assignments.AnyAsync(x => x.Year == 2027, TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    private async Task SetLockAsync(int id, bool locked, Guid owner)
    {
        await using var ctx = CreateContext();
        var a = await ctx.Assignments.SingleAsync(x => x.Id == id, TestContext.Current.CancellationToken);
        if (locked) a.Lock(owner, DateTime.UtcNow); else a.Unlock(owner, DateTime.UtcNow);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_locked_task_is_locked_in_the_next_year()
    {
        var a = await SeedAsync("A", null, "/1/", "5 26 001");
        var owner = Guid.NewGuid();
        await SetLockAsync(a.Id, true, owner);

        await TransferAsync(true, Item(a.Id));

        var copy = await CopyOfAsync(a.Id);
        copy.LockedAtUtc.ShouldNotBeNull();
        copy.LockedByGuid.ShouldBe(owner);
    }

    [Fact]
    public async Task A_subtree_under_a_lock_is_locked_once()
    {
        var a = await SeedAsync("A", null, "/1/", "5 26 001");
        var c = await SeedAsync("C", a.Id, "/1/1/", "5 26 001 001");
        await SetLockAsync(a.Id, true, Guid.NewGuid());

        await TransferAsync(true, Item(a.Id, c.Id));

        (await CopyOfAsync(a.Id)).LockedAtUtc.ShouldNotBeNull();
        var cCopy = await CopyOfAsync(c.Id);
        cCopy.LockedAtUtc.ShouldBeNull();
        await using var ctx = CreateContext();
        (await new AssignmentRepository(ctx).IsUnderLockAsync(cCopy.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_sub_task_moved_alone_from_under_a_lock_is_locked()
    {
        var a = await SeedAsync("A", null, "/1/", "5 26 001");
        var c = await SeedAsync("C", a.Id, "/1/1/", "5 26 001 001");
        var owner = Guid.NewGuid();
        await SetLockAsync(a.Id, true, owner);
        await TransferAsync(true, Item(a.Id));
        // Stands for a copy made before this fix.
        await SetLockAsync((await CopyOfAsync(a.Id)).Id, false, owner);

        await TransferAsync(true, Item(c.Id));

        (await CopyOfAsync(c.Id)).LockedAtUtc.ShouldNotBeNull();
    }
}
