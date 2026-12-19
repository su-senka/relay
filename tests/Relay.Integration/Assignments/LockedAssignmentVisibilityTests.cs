using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// The locked-assignment guarantee, end to end against SQL Server. hierarchyid's
/// <c>IsDescendantOf</c> has no in-memory translation, so these cannot run on the EF in-memory
/// provider - the whole predicate would silently change shape.
///
/// Shape of the fixture, all in department A, year 2026:
/// <code>
/// /1/      open        created by _stranger
/// /2/      LOCK ROOT   created by _lockOwner, _confidant is a Solver
/// /2/1/      under it  created by _lockOwner
/// /2/1/1/    under it  created by _stranger, _outsider is a Solver on THIS node only
/// /3/      open        created by _stranger, _outsider is a Solver
/// </code>
/// </summary>
public sealed class LockedAssignmentVisibilityTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private int _departmentA;

    private readonly Guid _lockOwner = Guid.NewGuid();
    private readonly Guid _confidant = Guid.NewGuid();
    private readonly Guid _confidantDeputy = Guid.NewGuid();
    private readonly Guid _outsider = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly Guid _departmentAdmin = Guid.NewGuid();
    private readonly Guid _ownFunctionary = Guid.NewGuid();
    private readonly Guid _ownFunctionaryDeputy = Guid.NewGuid();
    private readonly Guid _otherFunctionary = Guid.NewGuid();

    private int _open, _lockRoot, _underLock, _deepUnderLock, _otherOpen;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var departmentA = new Department { Code = 10, DepartmentName = "Department A", Abbreviation = "A" };
        ctx.Departments.Add(departmentA);
        ctx.People.AddRange(
            new Person { GUID = _lockOwner },
            new Person { GUID = _confidantDeputy },
            new Person { GUID = _confidant, DeputyGuid = _confidantDeputy },
            new Person { GUID = _outsider },
            new Person { GUID = _stranger },
            new Person { GUID = _departmentAdmin },
            new Person { GUID = _ownFunctionaryDeputy },
            new Person { GUID = _ownFunctionary, DeputyGuid = _ownFunctionaryDeputy },
            new Person { GUID = _otherFunctionary });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _departmentA = departmentA.Id;

        var ownFn = new Position { DepartmentId = _departmentA, ManagerGuid = _ownFunctionary, Abbreviation = "F1", PositionName = "Own" };
        var otherFn = new Position { DepartmentId = _departmentA, ManagerGuid = _otherFunctionary, Abbreviation = "F2", PositionName = "Other" };
        ctx.Positions.AddRange(ownFn, otherFn);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        departmentA.Admins.Add(await ctx.People.SingleAsync(p => p.GUID == _departmentAdmin, TestContext.Current.CancellationToken));
        departmentA.Members.AddRange(await ctx.People.ToListAsync(TestContext.Current.CancellationToken));

        var open = Node(_stranger, "10 26 001", "/1/", 1, null);

        var lockRoot = Node(_lockOwner, "10 26 002", "/2/", 1, null);
        lockRoot.AddParticipant(_confidant, Relationship.Solver);
        lockRoot.SetPosition(ownFn.Id);

        ctx.Assignments.AddRange(open, lockRoot);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        var underLock = Node(_lockOwner, "10 26 002 001", "/2/1/", 2, lockRoot.Id);
        ctx.Assignments.Add(underLock);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        var deepUnderLock = Node(_stranger, "10 26 002 001 001", "/2/1/1/", 3, underLock.Id);
        deepUnderLock.AddParticipant(_outsider, Relationship.Solver);

        var otherOpen = Node(_stranger, "10 26 003", "/3/", 1, null);
        otherOpen.AddParticipant(_outsider, Relationship.Solver);

        ctx.Assignments.AddRange(deepUnderLock, otherOpen);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        (_open, _lockRoot, _underLock, _deepUnderLock, _otherOpen) =
            (open.Id, lockRoot.Id, underLock.Id, deepUnderLock.Id, otherOpen.Id);
    }

    private Assignment Node(Guid createdBy, string code, string path, int level, int? parentId)
    {
        var a = Assignment.Create(createdBy, code, "", 2026, level, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_departmentA);
        return a;
    }

    private async Task LockTheRootAsync()
    {
        await using var ctx = CreateContext();
        var root = await ctx.Assignments.SingleAsync(a => a.Id == _lockRoot, TestContext.Current.CancellationToken);
        root.Lock(_lockOwner, DateTime.UtcNow);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static AssignmentGridFilters Grid(int departmentId, bool global = true)
        => new() { Year = 2026, DepartmentId = departmentId, Skip = 0, Take = 100, IsGlobalSearch = global };

    private async Task<List<int>> GridIdsFor(Guid user, bool bypassesLocks = false, bool global = true)
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var context = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(user, HasDepartmentScope: true, BypassesLocks: bypassesLocks), TestContext.Current.CancellationToken);

        var result = await repo.GetPrimaryByYearWithIncludesAsync(Grid(_departmentA, global), context);

        return result.Items.Select(i => i.Assignment.Id).ToList();
    }

    /// <summary>
    /// The default grid is roots-only, which takes the no-traversal branch of the predicate:
    /// clause 3 is dropped (a root has no ancestor assignment) and the lock test collapses to the
    /// row's own LockedAtUtc. This pins that the shortcut gives the same answers.
    /// </summary>
    [Fact]
    public async Task DefaultRootGrid_HidesALockedRoot_ExceptFromThoseInvolvedInIt()
    {
        await LockTheRootAsync();

        var stranger = await GridIdsFor(_stranger, global: false);
        stranger.ShouldContain(_open);
        stranger.ShouldContain(_otherOpen);
        stranger.ShouldNotContain(_lockRoot);

        // Involvement on a descendant of the lock root must not surface the root itself.
        var outsider = await GridIdsFor(_outsider, global: false);
        outsider.ShouldNotContain(_lockRoot);

        var owner = await GridIdsFor(_lockOwner, global: false);
        owner.ShouldContain(_lockRoot);

        var confidantDeputy = await GridIdsFor(_confidantDeputy, global: false);
        confidantDeputy.ShouldContain(_lockRoot);

        var blind = await GridIdsFor(_departmentAdmin, bypassesLocks: true, global: false);
        blind.ShouldContain(_lockRoot);
    }

    private async Task<bool> CanOpen(int id, Guid user, bool bypassesLocks = false)
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var context = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(user, HasDepartmentScope: true, BypassesLocks: bypassesLocks), TestContext.Current.CancellationToken);
        return await repo.IsVisibleAsync(id, context);
    }

    /// <summary>
    /// Opening one assignment by id (detail, edit data) answers exactly as the lists do: a guessed
    /// or shared id is no way around a lock.
    /// </summary>
    [Fact]
    public async Task OpeningByIdFollowsTheSameRuleAsTheLists()
    {
        (await CanOpen(_lockRoot, _stranger)).ShouldBeTrue("nothing is locked yet");

        await LockTheRootAsync();

        (await CanOpen(_open, _stranger)).ShouldBeTrue();
        (await CanOpen(_lockRoot, _stranger)).ShouldBeFalse();
        (await CanOpen(_underLock, _stranger)).ShouldBeFalse();
        (await CanOpen(_deepUnderLock, _stranger)).ShouldBeTrue("they created it");

        (await CanOpen(_lockRoot, _outsider)).ShouldBeFalse("involvement below the lock root does not surface it");
        (await CanOpen(_lockRoot, _lockOwner)).ShouldBeTrue();
        (await CanOpen(_underLock, _confidant)).ShouldBeTrue();
        (await CanOpen(_lockRoot, _confidantDeputy)).ShouldBeTrue();
        (await CanOpen(_lockRoot, _departmentAdmin, bypassesLocks: true)).ShouldBeTrue();

        (await CanOpen(int.MaxValue, _departmentAdmin, bypassesLocks: true)).ShouldBeFalse("it does not exist");
    }

    [Fact]
    public async Task OwnFunctionary_AndTheirDeputy_SeeTheLockedTree()
    {
        await LockTheRootAsync();

        foreach (var user in new[] { _ownFunctionary, _ownFunctionaryDeputy })
        {
            var ids = await GridIdsFor(user);
            ids.ShouldContain(_lockRoot);
            ids.ShouldContain(_underLock);
            ids.ShouldContain(_deepUnderLock);
            (await CanOpen(_lockRoot, user)).ShouldBeTrue();
            (await CanOpen(_deepUnderLock, user)).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task AnotherFunctionary_SeesNothingOfTheLockedTree_ButStillTheOpenOnes()
    {
        await LockTheRootAsync();

        var ids = await GridIdsFor(_otherFunctionary);
        ids.ShouldContain(_open);
        ids.ShouldNotContain(_lockRoot);
        ids.ShouldNotContain(_underLock);
        ids.ShouldNotContain(_deepUnderLock);
        (await CanOpen(_lockRoot, _otherFunctionary)).ShouldBeFalse();
    }

    [Fact]
    public async Task LockRetainedViewers_IncludeTheOwnFunctionaryAndDeputy_NotAnotherFunctionary()
    {
        await using var ctx = CreateContext();
        var root = await ctx.Assignments.AsNoTracking().SingleAsync(a => a.Id == _lockRoot, TestContext.Current.CancellationToken);

        var retained = await new AssignmentRepository(ctx).GetLockRetainedViewersAsync(root.HierarchyPath, TestContext.Current.CancellationToken);

        retained.ShouldContain(_ownFunctionary);
        retained.ShouldContain(_ownFunctionaryDeputy);
        retained.ShouldNotContain(_otherFunctionary);
    }

    [Fact]
    public async Task AncestorChainParticipation_CountsTheOwnFunctionary()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        (await repo.HasDirectParticipationInAncestorChainAsync(_deepUnderLock, _ownFunctionary, TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await repo.HasDirectParticipationInAncestorChainAsync(_deepUnderLock, _otherFunctionary, TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task WithNothingLocked_EveryoneWithDepartmentScopeStillSeesTheWholeDepartment()
    {
        var ids = await GridIdsFor(_outsider);

        ids.ShouldContain(_open);
        ids.ShouldContain(_lockRoot);
        ids.ShouldContain(_underLock);
        ids.ShouldContain(_deepUnderLock);
        ids.ShouldContain(_otherOpen);
    }

    [Fact]
    public async Task LockedSubtree_IsHiddenFromAnUninvolvedDepartmentMember()
    {
        await LockTheRootAsync();

        var ids = await GridIdsFor(_stranger);

        // _stranger created two nodes inside the locked subtree, so those stay visible to them,
        // but they are not involved at or above the lock root.
        ids.ShouldContain(_open);
        ids.ShouldContain(_otherOpen);
        ids.ShouldNotContain(_lockRoot);
        ids.ShouldContain(_deepUnderLock);
        ids.ShouldNotContain(_underLock);
    }

    [Fact]
    public async Task LockedSubtree_IsHiddenFromSomeoneInvolvedOnlyOnASiblingBranch()
    {
        await LockTheRootAsync();

        var ids = await GridIdsFor(_outsider);

        ids.ShouldContain(_otherOpen);
        ids.ShouldNotContain(_lockRoot);
        ids.ShouldNotContain(_underLock);
        // _outsider is a Solver on this node itself, so clause 2 still grants it even when locked.
        ids.ShouldContain(_deepUnderLock);
    }

    [Fact]
    public async Task LockOwner_SeesTheWholeLockedSubtreeBelowThem()
    {
        await LockTheRootAsync();

        var ids = await GridIdsFor(_lockOwner);

        ids.ShouldContain(_lockRoot);
        ids.ShouldContain(_underLock);
        ids.ShouldContain(_deepUnderLock);
    }

    [Fact]
    public async Task ParticipantOnTheLockRoot_SeesTheSubtreeBelowIt()
    {
        await LockTheRootAsync();

        var ids = await GridIdsFor(_confidant);

        ids.ShouldContain(_lockRoot);
        ids.ShouldContain(_underLock);
        ids.ShouldContain(_deepUnderLock);
    }

    [Fact]
    public async Task DeputyOfAParticipant_SeesTheLockedSubtree()
    {
        await LockTheRootAsync();

        var ids = await GridIdsFor(_confidantDeputy);

        ids.ShouldContain(_lockRoot);
        ids.ShouldContain(_underLock);
        ids.ShouldContain(_deepUnderLock);
    }

    [Fact]
    public async Task LockBlindViewer_SeesEverythingInTheDepartment()
    {
        await LockTheRootAsync();

        // Super-admins and admins of the department being read resolve to BypassesLocks.
        var ids = await GridIdsFor(_departmentAdmin, bypassesLocks: true);

        ids.ShouldContain(_open);
        ids.ShouldContain(_lockRoot);
        ids.ShouldContain(_underLock);
        ids.ShouldContain(_deepUnderLock);
        ids.ShouldContain(_otherOpen);
    }

    [Fact]
    public async Task SubtreeExpansion_DoesNotLeakLockedChildren()
    {
        await LockTheRootAsync();

        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var strangerContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_stranger, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        var strangerChildren = await repo.GetSubordinatesWithIncludesAsync(_lockRoot, strangerContext);
        strangerChildren.Select(i => i.Assignment.Id).ShouldNotContain(_underLock);

        var ownerContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_lockOwner, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        var ownerChildren = await repo.GetSubordinatesWithIncludesAsync(_lockRoot, ownerContext);
        ownerChildren.Select(i => i.Assignment.Id).ShouldContain(_underLock);
    }

    [Fact]
    public async Task HierarchyChildren_DoNotLeakLockedNodes()
    {
        await LockTheRootAsync();

        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var strangerContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_stranger, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        (await repo.GetHierarchyChildrenAsync(_lockRoot, strangerContext))
            .Select(n => n.Id).ShouldNotContain(_underLock);

        (await repo.GetAssignmentHierarchyById(_underLock, strangerContext)).ShouldBeNull();

        var ownerContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_lockOwner, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        (await repo.GetAssignmentHierarchyById(_underLock, ownerContext)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Counts_ExcludeLockedRowsForUninvolvedViewers()
    {
        await LockTheRootAsync();

        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var strangerContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_stranger, HasDepartmentScope: true), TestContext.Current.CancellationToken);
        var blindContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_departmentAdmin, HasDepartmentScope: true, BypassesLocks: true), TestContext.Current.CancellationToken);

        // Three roots exist; the locked one drops out for the uninvolved viewer.
        (await repo.CountPrimaryByYearAsync(2026, _departmentA, blindContext)).ShouldBe(3);
        (await repo.CountPrimaryByYearAsync(2026, _departmentA, strangerContext)).ShouldBe(2);

        // Two non-root rows exist, both inside the lock; _stranger created the deeper one.
        (await repo.CountSecondaryByYearAsync(2026, _departmentA, blindContext)).ShouldBe(2);
        (await repo.CountSecondaryByYearAsync(2026, _departmentA, strangerContext)).ShouldBe(1);

        (await repo.CountSubordinates(_lockRoot, strangerContext)).ShouldBe(0);
        (await repo.CountSubordinates(_lockRoot, blindContext)).ShouldBe(1);
    }

    [Fact]
    public async Task LateAssignmentReads_ExcludeLockedRows()
    {
        await using (var ctx = CreateContext())
        {
            // Make every row overdue and ongoing so the late query has something to return.
            foreach (var a in await ctx.Assignments.ToListAsync(TestContext.Current.CancellationToken))
                a.Reschedule(new DateTime(2026, 1, 1), DateTime.Today.AddDays(-5));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await LockTheRootAsync();

        await using var read = CreateContext();
        var repo = new AssignmentRepository(read);

        var strangerContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_stranger, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var blindContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_departmentAdmin, HasDepartmentScope: true, BypassesLocks: true), TestContext.Current.CancellationToken);

        // All five rows are late; the stranger loses the locked root and the row under it, keeping
        // the deepest one, which they created.
        (await repo.CountYearsLateAssignmentsAsync(2026, _departmentA, blindContext)).ShouldBe(5);
        (await repo.CountYearsLateAssignmentsAsync(2026, _departmentA, strangerContext)).ShouldBe(3);
    }

    [Fact]
    public async Task CodeSearch_ExcludesLockedRoots()
    {
        await LockTheRootAsync();

        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        var strangerContext = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_stranger, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var hits = (await repo.SearchPrimaryByCode("10 26", 50, strangerContext)).Select(a => a.Id).ToList();

        hits.ShouldContain(_open);
        hits.ShouldContain(_otherOpen);
        hits.ShouldNotContain(_lockRoot);
    }

    [Fact]
    public async Task IsUnderLock_IsTrueForTheRootAndEveryDescendant()
    {
        await LockTheRootAsync();

        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        (await repo.IsUnderLockAsync(_lockRoot, TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await repo.IsUnderLockAsync(_underLock, TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await repo.IsUnderLockAsync(_deepUnderLock, TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await repo.IsUnderLockAsync(_open, TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task AncestorChainParticipation_IsNarrowerThanRootTreeParticipation()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        // _outsider is a Solver on /2/1/1/ only. Root-tree participation grants them the whole
        // /2/ tree; ancestor-chain participation does not grant the nodes above them.
        (await repo.HasDirectParticipationInRootTreeAsync(_underLock, _outsider)).ShouldBeTrue();
        (await repo.HasDirectParticipationInAncestorChainAsync(_underLock, _outsider, TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await repo.HasDirectParticipationInAncestorChainAsync(_deepUnderLock, _outsider, TestContext.Current.CancellationToken)).ShouldBeTrue();

        // The lock owner owns the work above, so the chain grants them the whole subtree.
        (await repo.HasDirectParticipationInAncestorChainAsync(_deepUnderLock, _lockOwner, TestContext.Current.CancellationToken)).ShouldBeTrue();

        // Deputies count as involved.
        (await repo.HasDirectParticipationInAncestorChainAsync(_deepUnderLock, _confidantDeputy, TestContext.Current.CancellationToken)).ShouldBeTrue();
    }
}
