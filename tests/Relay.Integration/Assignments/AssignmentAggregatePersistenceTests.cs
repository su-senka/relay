using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

public sealed class AssignmentAggregatePersistenceTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private int _baselineDepartmentId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 1, DepartmentName = "Baseline", Abbreviation = "B" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync();
        _baselineDepartmentId = department.Id;
    }

    private Assignment NewAssignment(Guid createdBy, string name, int level, int? parentId, string path, string code)
    {
        var a = Assignment.Create(createdBy, name, "", 2026, level, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_baselineDepartmentId);
        return a;
    }

    [Fact]
    public async Task OwnedCollections_RoundTripThroughBackingFields()
    {
        var creator = Guid.NewGuid();
        var participant = Guid.NewGuid();
        int assignmentId, departmentId, sectionId, tagId;

        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 5, DepartmentName = "Department", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = creator });
            ctx.People.Add(new Person { GUID = participant });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            departmentId = department.Id;

            var section = new Section { Name = "Section", DepartmentId = departmentId };
            var tag = new Tag { Name = "urgent" };
            ctx.Sections.Add(section);
            ctx.Tags.Add(tag);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            sectionId = section.Id;
            tagId = tag.Id;

            var a = NewAssignment(creator, "A", 1, null, "/1/", "5 26 005");
            a.AddParticipant(participant, Relationship.Coworker);
            a.AddDepartment(departmentId);
            a.AddSection(section);
            a.SetTags([tag]);
            ctx.Assignments.Add(a);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            assignmentId = a.Id;
        }

        await using (var ctx = CreateContext())
        {
            var a = await ctx.Assignments
                .Include(x => x.AssignmentPeople)
                .Include(x => x.AssignmentDepartments)
                .Include(x => x.Sections)
                .Include(x => x.Tags)
                .SingleAsync(x => x.Id == assignmentId, TestContext.Current.CancellationToken);

            a.AssignmentPeople.ShouldContain(p => p.PersonGuid == participant && p.Relationship == Relationship.Coworker);
            a.AssignmentDepartments.ShouldContain(u => u.DepartmentId == departmentId);
            a.Sections.ShouldContain(c => c.Id == sectionId);
            a.Tags.ShouldContain(t => t.Id == tagId);
        }
    }

    [Fact]
    public async Task GetFirstUnusedPrimaryNumber_ParsesNewFormat_AndFiltersByPrimaryDepartment()
    {
        var creator = Guid.NewGuid();
        int departmentA, departmentB;

        await using (var ctx = CreateContext())
        {
            var a = new Department { Code = 5, DepartmentName = "A", Abbreviation = "A" };
            var b = new Department { Code = 9, DepartmentName = "B", Abbreviation = "B" };
            ctx.Departments.AddRange(a, b);
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            departmentA = a.Id;
            departmentB = b.Id;

            var r1 = NewAssignment(creator, "A3", 1, null, "/1/", "5 26 003");
            r1.SetPrimaryDepartment(departmentA);
            var r2 = NewAssignment(creator, "A5", 1, null, "/2/", "5 26 005");
            r2.SetPrimaryDepartment(departmentA);
            var other = NewAssignment(creator, "B1", 1, null, "/3/", "9 26 001");
            other.SetPrimaryDepartment(departmentB);
            ctx.Assignments.AddRange(r1, r2, other);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            (await new AssignmentRepository(ctx).GetFirstUnusedPrimaryNumberAsync(2026, departmentA)).ShouldBe(1);
        }
    }

    [Fact]
    public async Task StorageKey_IsThePublicId_AndThrowsWhenMissing()
    {
        var creator = Guid.NewGuid();
        int assignmentId;
        Guid publicId;

        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var a = NewAssignment(creator, "A", 1, null, "/1/", "5 26 005");
            ctx.Assignments.Add(a);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            assignmentId = a.Id;
            publicId = a.PublicId;
        }

        await using (var ctx = CreateContext())
        {
            var repo = new AssignmentRepository(ctx);

            (await repo.GetAssignmentStorageKeyAsync(assignmentId, CancellationToken.None)).ShouldBe(publicId);

            await Should.ThrowAsync<AssignmentStorageIntegrityException>(
                () => repo.GetAssignmentStorageKeyAsync(999_999, CancellationToken.None));
        }
    }

    [Fact]
    public async Task PrimaryDepartment_RoundTripsAndIsReadableViaGetDepartmentId()
    {
        var creator = Guid.NewGuid();
        int departmentId, assignmentId;

        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 5, DepartmentName = "Department", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            departmentId = department.Id;

            var a = NewAssignment(creator, "A", 1, null, "/1/", "5 26 005");
            a.AddDepartment(departmentId);
            a.SetPrimaryDepartment(departmentId);
            ctx.Assignments.Add(a);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            assignmentId = a.Id;
        }

        await using (var ctx = CreateContext())
        {
            (await ctx.Assignments.SingleAsync(a => a.Id == assignmentId,
                TestContext.Current.CancellationToken)).PrimaryDepartmentId.ShouldBe(departmentId);
            (await new AssignmentRepository(ctx).GetDepartmentIdAsync(assignmentId)).ShouldBe(departmentId);
        }
    }

    [Fact]
    public async Task PublicId_IsGeneratedUnique_AndRoundTrips()
    {
        var creator = Guid.NewGuid();
        Guid publicId1, publicId2;

        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var a1 = NewAssignment(creator, "A1", 1, null, "/1/", "5 26 005");
            var a2 = NewAssignment(creator, "A2", 1, null, "/2/", "5 26 006");
            publicId1 = a1.PublicId;
            publicId2 = a2.PublicId;
            ctx.Assignments.AddRange(a1, a2);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        publicId1.ShouldNotBe(Guid.Empty);
        publicId2.ShouldNotBe(Guid.Empty);
        publicId1.ShouldNotBe(publicId2);

        await using (var ctx = CreateContext())
        {
            (await ctx.Assignments.SingleAsync(a => a.PublicId == publicId1, TestContext.Current.CancellationToken)).Name.ShouldBe("A1");
        }
    }

    [Fact]
    public async Task Responsible_DefaultsToCreator_AndRoundTrips()
    {
        var creator = Guid.NewGuid();
        var responsible = Guid.NewGuid();
        int defaultedId, explicitId;

        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            ctx.People.Add(new Person { GUID = responsible });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var defaulted = NewAssignment(creator, "Defaulted", 1, null, "/1/", "5 26 005");
            ctx.Assignments.Add(defaulted);

            var withResponsible = Assignment.Create(creator, "Explicit", "", 2026, 1, null, null,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow,
                responsibleGuid: responsible);
            withResponsible.AssignHierarchyPath(HierarchyId.Parse("/2/"));
            withResponsible.AssignCode("5 26 006");
            withResponsible.SetPrimaryDepartment(_baselineDepartmentId);
            ctx.Assignments.Add(withResponsible);

            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            defaultedId = defaulted.Id;
            explicitId = withResponsible.Id;
        }

        await using (var ctx = CreateContext())
        {
            (await ctx.Assignments.SingleAsync(a => a.Id == defaultedId,
                TestContext.Current.CancellationToken)).ResponsibleGuid.ShouldBe(creator);
            (await ctx.Assignments.SingleAsync(a => a.Id == explicitId,
                TestContext.Current.CancellationToken)).ResponsibleGuid.ShouldBe(responsible);
        }
    }

    [Fact]
    public async Task HierarchyProjections_TranslateAndPopulateNodes()
    {
        var creator = Guid.NewGuid();
        var solver = Guid.NewGuid();
        int rootId;

        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            ctx.People.Add(new Person { GUID = solver });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var root = NewAssignment(creator, "Root", 1, null, "/1/", "5 26 005");
            root.AddParticipant(solver, Relationship.Solver);
            ctx.Assignments.Add(root);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            rootId = root.Id;

            var child = NewAssignment(creator, "Child", 2, rootId, "/1/1/", "5 26 005 002");
            child.AddParticipant(solver, Relationship.Solver);
            ctx.Assignments.Add(child);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            // Inserted later but numbered first: the tree lists it first.
            ctx.Assignments.Add(NewAssignment(creator, "Earlier", 2, rootId, "/1/2/", "5 26 005 001"));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            var repo = new AssignmentRepository(ctx);

            var node = await repo.GetAssignmentHierarchyById(rootId, AssignmentVisibilityContext.System);
            node.ShouldNotBeNull();
            node!.Id.ShouldBe(rootId);
            node.RootId.ShouldBe(rootId);
            node.HasChildren.ShouldBeTrue();
            node.AssignmentPeople.ShouldContain(p => p.PersonGuid == solver && p.Relationship == Relationship.Solver);

            node.DateOfExpectedCompletion.ShouldBe(new DateTime(2026, 12, 31));

            var children = await repo.GetHierarchyChildrenAsync(rootId, AssignmentVisibilityContext.System);
            children.Select(c => c.Name).ShouldBe(["Earlier", "Child"]);
            children[1].HasChildren.ShouldBeFalse();
            children[1].ParentState.ShouldBeNull();
            children[1].AssignmentPeople.ShouldContain(p => p.PersonGuid == solver);
            children[1].DateStarted.ShouldBe(new DateTime(2026, 1, 1));
            children[1].DateOfExpectedCompletion.ShouldBe(new DateTime(2026, 12, 31));
        }
    }

    [Fact]
    public async Task GetSubordinatesWithIncludes_ReturnsListItemsWithHasChildren()
    {
        var creator = Guid.NewGuid();
        int rootId;

        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var root = NewAssignment(creator, "Root", 1, null, "/1/", "5 26 005");
            ctx.Assignments.Add(root);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            rootId = root.Id;

            var child = NewAssignment(creator, "Child", 2, rootId, "/1/1/", "5 26 005 001");
            ctx.Assignments.Add(child);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var grandchild = NewAssignment(creator, "Grandchild", 3, child.Id, "/1/1/1/", "5 26 005 001 001");
            ctx.Assignments.Add(grandchild);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            var items = await new AssignmentRepository(ctx).GetSubordinatesWithIncludesAsync(
                rootId, AssignmentVisibilityContext.System);

            var child = items.ShouldHaveSingleItem();
            child.Assignment.Name.ShouldBe("Child");
            child.HasChildren.ShouldBeTrue();
        }
    }

    [Fact]
    public async Task SearchPrimaryByCode_ReturnsMatchingRootsAsRealEntities()
    {
        var creator = Guid.NewGuid();

        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 5, DepartmentName = "Department", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var root = NewAssignment(creator, "Findable", 1, null, "/1/", "5 26 005");
            root.AddDepartment(department.Id);
            ctx.Assignments.Add(root);

            var child = NewAssignment(creator, "Child", 2, null, "/2/", "5 26 006");
            ctx.Assignments.Add(child);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            var results = (await new AssignmentRepository(ctx).SearchPrimaryByCode(
                "26 005", 10, AssignmentVisibilityContext.System)).ToList();

            var hit = results.ShouldHaveSingleItem();
            hit.Code.ShouldBe("5 26 005");
            hit.Name.ShouldBe("Findable");
            hit.DateCreated.ShouldNotBe(default);
        }
    }

    [Fact]
    public async Task SearchPrimaryByCode_ReturnsNoMoreThanAmount_InCodeOrder()
    {
        var creator = Guid.NewGuid();
        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            ctx.Assignments.AddRange(
                NewAssignment(creator, "C", 1, null, "/3/", "5 26 003"),
                NewAssignment(creator, "A", 1, null, "/1/", "5 26 001"),
                NewAssignment(creator, "B", 1, null, "/2/", "5 26 002"));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var hits = (await new AssignmentRepository(read).SearchPrimaryByCode("5 26", 1, AssignmentVisibilityContext.System)).ToList();

        hits.ShouldHaveSingleItem().Code.ShouldBe("5 26 001");
    }

    [Fact]
    public async Task SoftDelete_HidesFromNormalReads_ButKeepsRowForOptOutAndTemporalHistory()
    {
        var creator = Guid.NewGuid();
        int deletedId, survivorId;

        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var doomed = NewAssignment(creator, "ToDelete", 1, null, "/1/", "5 26 005");
            var survivor = NewAssignment(creator, "Survivor", 1, null, "/2/", "5 26 006");
            ctx.Assignments.AddRange(doomed, survivor);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            deletedId = doomed.Id;
            survivorId = survivor.Id;

            doomed.SoftDelete(DateTime.UtcNow);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var ctx = CreateContext())
        {
            (await ctx.Assignments.AnyAsync(x => x.Id == deletedId, TestContext.Current.CancellationToken)).ShouldBeFalse();
            (await ctx.Assignments.AnyAsync(x => x.Id == survivorId, TestContext.Current.CancellationToken)).ShouldBeTrue();

            var raw = await ctx.Assignments.IgnoreQueryFilters().SingleAsync(x => x.Id == deletedId, TestContext.Current.CancellationToken);
            raw.DeletedAtUtc.ShouldNotBeNull();

            var versions = await ctx.Assignments
                .TemporalAll()
                .IgnoreQueryFilters()
                .Where(x => x.Id == deletedId)
                .CountAsync(TestContext.Current.CancellationToken);
            versions.ShouldBeGreaterThanOrEqualTo(2);
        }
    }

    [Fact]
    public async Task Code_IsUniqueAmongActive_ButAllowsASoftDeletedDuplicate()
    {
        var creator = Guid.NewGuid();

        await using (var ctx = CreateContext())
        {
            ctx.People.Add(new Person { GUID = creator });
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            ctx.Assignments.Add(NewAssignment(creator, "A", 1, null, "/1/", "5 26 005"));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            ctx.Assignments.Add(NewAssignment(creator, "Dup", 1, null, "/2/", "5 26 005"));
            await Should.ThrowAsync<DbUpdateException>(async () => await ctx.SaveChangesAsync());
        }

        await using (var ctx = CreateContext())
        {
            var original = await ctx.Assignments.SingleAsync(x => x.Code == "5 26 005", TestContext.Current.CancellationToken);
            original.SoftDelete(DateTime.UtcNow);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            ctx.Assignments.Add(NewAssignment(creator, "Reused", 1, null, "/3/", "5 26 005"));
            await Should.NotThrowAsync(async () => await ctx.SaveChangesAsync());

            (await ctx.Assignments.CountAsync(x => x.Code == "5 26 005", TestContext.Current.CancellationToken)).ShouldBe(1);
        }
    }
}
