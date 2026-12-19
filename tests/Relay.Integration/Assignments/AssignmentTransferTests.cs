using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Commands.CopyToNextYear;
using Relay.Core.Features.Assignments.Contracts.Commands.TransferAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

public sealed class AssignmentTransferTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static CopyToNextYearHandler BuildHandler(RelayContext ctx)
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

        var domainService = new AssignmentDomainService(uow);
        return new CopyToNextYearHandler(uow, domainService);
    }

    private static Assignment Seed(
        RelayContext ctx, Guid author, int departmentId, string name, int level, int? parentId, string path, string code, int year = 2026)
    {
        var a = Assignment.Create(author, name, "", year, level, parentId, null,
            new DateTime(year, 1, 1), new DateTime(year, 12, 31), 0, DateTime.UtcNow, responsibleGuid: author);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        a.AddDepartment(departmentId);
        ctx.Assignments.Add(a);
        return a;
    }

    private static TransferAssignmentDto TransferRootWithChild(Guid author, int rootId, int childId) => new()
    {
        AuthorGuid = author,
        AssignmentsTransferDataBo =
        [
            new AssignmentTransferItem
            {
                Id = rootId,
                ChildrenToTransfer = [new AssignmentTransferItem { Id = childId }],
            },
        ],
    };

    [Fact]
    public async Task Execute_TransfersFullSubtree_PreservingNumbersIntoNextYear()
    {
        var author = Guid.NewGuid();
        int rootId, childId, departmentId;

        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 5, DepartmentName = "U", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = author });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            departmentId = department.Id;

            var root = Seed(ctx, author, departmentId, "Root", 1, null, "/1/", "5 26 005");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            var child = Seed(ctx, author, departmentId, "Child", 2, root.Id, "/1/1/", "5 26 005 003");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            rootId = root.Id;
            childId = child.Id;
        }

        TransferResult result;
        await using (var ctx = CreateContext())
            result = await BuildHandler(ctx).Handle(
                new CopyToNextYearCommand(TransferRootWithChild(author, rootId, childId), Force: true),
                    TestContext.Current.CancellationToken);

        result.Executed.ShouldBeTrue();
        result.Conflicts.ShouldBeEmpty();
        result.Transferred.Count.ShouldBe(2);

        await using (var verify = CreateContext())
        {
            var newRoot = await verify.Assignments.SingleAsync(a => a.Year == 2027 && a.ParentId == null,
                TestContext.Current.CancellationToken);
            newRoot.Code.ShouldBe("5 27 005");
            newRoot.TransferedFromId.ShouldBe(rootId);

            var newChild = await verify.Assignments.SingleAsync(a => a.Year == 2027 && a.ParentId == newRoot.Id,
                TestContext.Current.CancellationToken);
            newChild.Code.ShouldBe("5 27 005 003");
            newChild.TransferedFromId.ShouldBe(childId);
        }
    }

    [Fact]
    public async Task Check_ReportsExistingTargetConflict_AndWritesNothing()
    {
        var author = Guid.NewGuid();
        int rootId, childId, existingId;

        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 5, DepartmentName = "U", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = author });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var root = Seed(ctx, author, department.Id, "Root", 1, null, "/1/", "5 26 005");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            var child = Seed(ctx, author, department.Id, "Child", 2, root.Id, "/1/1/", "5 26 005 003");
            var existing = Seed(ctx, author, department.Id, "Already there", 1, null, "/2/", "5 27 005", year: 2027);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            rootId = root.Id;
            childId = child.Id;
            existingId = existing.Id;
        }

        TransferResult check;
        await using (var ctx = CreateContext())
            check = await BuildHandler(ctx).Handle(
                new CopyToNextYearCommand(TransferRootWithChild(author, rootId, childId), Force: false),
                    TestContext.Current.CancellationToken);

        check.Executed.ShouldBeFalse();
        check.Transferred.ShouldBeEmpty();
        var conflict = check.Conflicts.ShouldHaveSingleItem();
        conflict.Kind.ShouldBe(TransferConflictKind.ExistingTarget);
        conflict.TargetCode.ShouldBe("5 27 005");
        conflict.OriginId.ShouldBe(rootId);

        await using (var verify = CreateContext())
        {
            var root2027 = await verify.Assignments.SingleAsync(a => a.Year == 2027 && a.ParentId == null,
                TestContext.Current.CancellationToken);
            root2027.Id.ShouldBe(existingId);
        }
    }

    [Fact]
    public async Task Execute_WithForce_OverridesExistingTarget_BySoftDeletingItsSubtree()
    {
        var author = Guid.NewGuid();
        int rootId, childId, existingId, existingChildId;

        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 5, DepartmentName = "U", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = author });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var root = Seed(ctx, author, department.Id, "Root", 1, null, "/1/", "5 26 005");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            var child = Seed(ctx, author, department.Id, "Child", 2, root.Id, "/1/1/", "5 26 005 003");
            var existing = Seed(ctx, author, department.Id, "Old target", 1, null, "/2/", "5 27 005", year: 2027);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            var existingChild = Seed(ctx, author, department.Id, "Old sub", 2, existing.Id, "/2/1/", "5 27 005 007", year: 2027);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            rootId = root.Id;
            childId = child.Id;
            existingId = existing.Id;
            existingChildId = existingChild.Id;
        }

        TransferResult result;
        await using (var ctx = CreateContext())
            result = await BuildHandler(ctx).Handle(
                new CopyToNextYearCommand(TransferRootWithChild(author, rootId, childId), Force: true),
                    TestContext.Current.CancellationToken);

        result.Executed.ShouldBeTrue();
        result.Conflicts.ShouldHaveSingleItem().Kind.ShouldBe(TransferConflictKind.ExistingTarget);

        await using (var verify = CreateContext())
        {
            (await verify.Assignments.AnyAsync(a => a.Id == existingId, TestContext.Current.CancellationToken)).ShouldBeFalse();
            (await verify.Assignments.AnyAsync(a => a.Id == existingChildId, TestContext.Current.CancellationToken)).ShouldBeFalse();
            var oldRoot = await verify.Assignments.IgnoreQueryFilters().SingleAsync(a => a.Id == existingId,
                TestContext.Current.CancellationToken);
            oldRoot.DeletedAtUtc.ShouldNotBeNull();

            var active = await verify.Assignments.SingleAsync(a => a.Year == 2027 && a.ParentId == null,
                TestContext.Current.CancellationToken);
            active.Id.ShouldNotBe(existingId);
            active.Code.ShouldBe("5 27 005");
            active.TransferedFromId.ShouldBe(rootId);
        }
    }
}
