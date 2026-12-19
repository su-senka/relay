using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.ReassignChildrenOwner;
using Relay.Core.Features.Assignments.Contracts.Commands.ReassignChildrenOwner;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Assignments.Queries.CountChildrenOwnedBy;
using Relay.Core.Features.Auditing;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// After a Solver change from A to B, B replaces A as Responsible of the DIRECT sub-tasks A owns
///: not of deeper levels, not of sub-tasks with another Responsible, and not of
/// the ones the caller may not change (those are skipped). One history entry per changed sub-task.
/// </summary>
public sealed class ReassignChildrenOwnerTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _a = Guid.NewGuid();      // the old Solver, Responsible of the sub-tasks
    private readonly Guid _b = Guid.NewGuid();      // the new Solver and the caller
    private readonly Guid _c = Guid.NewGuid();      // another Responsible
    private readonly Guid _stranger = Guid.NewGuid();
    private int _parent, _mine1, _mine2, _otherOwner, _notMine, _grandchild, _deleted;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();
        foreach (var g in new[] { _a, _b, _c, _stranger })
            ctx.People.Add(new Person { GUID = g });
        var department = new Department { Code = 12, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);

        var root = Node("/1/", "12 26 001", null, department.Id, creator: _stranger, owner: _stranger);
        ctx.Assignments.Add(root);
        await ctx.SaveChangesAsync(ct);
        var parent = Node("/1/1/", "12 26 001 01", root.Id, department.Id, creator: _stranger, owner: _stranger);
        parent.AddParticipant(_b, Relationship.Solver);
        ctx.Assignments.Add(parent);
        await ctx.SaveChangesAsync(ct);

        // The caller (B) created the first three, so B may change their Responsible; not the fourth.
        var mine1 = Node("/1/1/1/", "12 26 001 01 01", parent.Id, department.Id, creator: _b, owner: _a);
        var mine2 = Node("/1/1/2/", "12 26 001 01 02", parent.Id, department.Id, creator: _b, owner: _a);
        var other = Node("/1/1/3/", "12 26 001 01 03", parent.Id, department.Id, creator: _b, owner: _c);
        var notMine = Node("/1/1/4/", "12 26 001 01 04", parent.Id, department.Id, creator: _stranger, owner: _a);
        var deleted = Node("/1/1/5/", "12 26 001 01 05", parent.Id, department.Id, creator: _b, owner: _a);
        deleted.SoftDelete(DateTime.UtcNow);
        ctx.Assignments.AddRange(mine1, mine2, other, notMine, deleted);
        await ctx.SaveChangesAsync(ct);
        var grandchild = Node("/1/1/1/1/", "12 26 001 01 01 01", mine1.Id, department.Id, creator: _b, owner: _a);
        ctx.Assignments.Add(grandchild);
        await ctx.SaveChangesAsync(ct);

        (_parent, _mine1, _mine2, _otherOwner, _notMine, _grandchild, _deleted)
            = (parent.Id, mine1.Id, mine2.Id, other.Id, notMine.Id, grandchild.Id, deleted.Id);
    }

    [Fact]
    public async Task The_count_is_the_live_direct_sub_tasks_of_A_and_those_the_caller_may_change()
    {
        var answer = await Run(async (session, selector) =>
            await new CountChildrenOwnedByHandler(session.UnitOfWork, selector)
                .Handle(new CountChildrenOwnedByQuery(_parent, _a), TestContext.Current.CancellationToken));

        // mine1, mine2 and notMine; not the grandchild, not C's, not the deleted one.
        answer.Count.ShouldBe(3);
        answer.Changeable.ShouldBe(2);
    }

    [Fact]
    public async Task Only_direct_sub_tasks_of_A_change_and_the_unauthorized_one_is_skipped()
    {
        var answer = await Reassign();

        answer.Changed.ShouldBe(2);
        answer.Skipped.ShouldBe(1);
        (await OwnerOf(_mine1)).ShouldBe(_b);
        (await OwnerOf(_mine2)).ShouldBe(_b);
        (await OwnerOf(_grandchild)).ShouldBe(_a);   // deeper level untouched
        (await OwnerOf(_otherOwner)).ShouldBe(_c);   // another Responsible untouched
        (await OwnerOf(_notMine)).ShouldBe(_a);      // not the caller's to change
        (await OwnerOf(_deleted)).ShouldBe(_a);
    }

    [Fact]
    public async Task A_history_entry_is_written_for_each_changed_sub_task_and_for_no_other()
    {
        await Reassign();

        await using var read = CreateContext();
        var changed = (await read.ChangeLog.ToListAsync(TestContext.Current.CancellationToken))
            .Where(e => e.Fields.Any(f => f.Field == AuditFieldKeys.Responsible))
            .Select(e => e.AssignmentId).ToList();

        changed.Order().ShouldBe(new[] { _mine1, _mine2 }.Order());
    }

    private Task<ReassignChildrenOwnerResponse> Reassign()
        => Run(async (session, selector) =>
            await new ReassignChildrenOwnerHandler(session, selector)
                .Handle(new ReassignChildrenOwnerCommand(_parent, _a, _b), TestContext.Current.CancellationToken));

    private async Task<T> Run<T>(
        Func<Relay.Core.Features.Assignments.Commands.InlineEdit.InlineEditSession, ChildOwnerSelector, Task<T>> run)
        => await InlineEdits.RunAsync(Fixture.ConnectionString, _b, (session, _) =>
        {
            var caller = Substitute.For<ICurrentUserPrincipal>();
            caller.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, _b.ToString("D"))], authenticationType: "Test")));
            var selector = new ChildOwnerSelector(session.UnitOfWork, caller, new AssignmentAuthorizationService(session.UnitOfWork));
            return run(session, selector);
        });

    private async Task<Guid> OwnerOf(int id)
    {
        await using var read = CreateContext();
        return await read.Assignments.IgnoreQueryFilters().Where(a => a.Id == id)
            .Select(a => a.ResponsibleGuid).SingleAsync(TestContext.Current.CancellationToken);
    }

    private static Assignment Node(string path, string code, int? parentId, int departmentId, Guid creator, Guid owner)
    {
        var a = Assignment.Create(creator, "Task " + code, "", 2026, 0, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }
}
