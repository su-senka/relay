using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Persons.Mapping;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// Cancel / reopen, through the inline State edit on SQL Server:
/// <list type="bullet">
/// <item>Canceling a task cancels its open descendants at any depth, remembering each one's state.</item>
/// <item>Completed and already-canceled descendants are untouched, and stay so on reopen.</item>
/// <item>Reopening restores exactly what the cancel canceled; a cascaded one can't reopen on its own.</item>
/// </list>
/// </summary>
public sealed class CancelCascadeTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _owner = Guid.NewGuid();
    private int _root, _child, _grandchild, _done, _ownCancel;

    // root ─┬─ child (Ongoing) ── grandchild (In review)
    //       ├─ done (Completed)
    //       └─ ownCancel (Canceled on its own)
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = _owner });
        await ctx.SaveChangesAsync(ct);

        var root = Node(ctx, department.Id, null, "/1/", "7 26 001", "Root");
        await ctx.SaveChangesAsync(ct);
        var child = Node(ctx, department.Id, root.Id, "/1/1/", "7 26 001 01", "Child");
        var done = Node(ctx, department.Id, root.Id, "/1/2/", "7 26 001 02", "Done");
        done.ChangeState(State.Completed, new DateTime(2026, 5, 1));
        var ownCancel = Node(ctx, department.Id, root.Id, "/1/3/", "7 26 001 03", "Canceled on its own");
        ownCancel.ChangeState(State.Canceled, new DateTime(2026, 5, 2));
        await ctx.SaveChangesAsync(ct);
        var grandchild = Node(ctx, department.Id, child.Id, "/1/1/1/", "7 26 001 01 01", "Vnuk");
        grandchild.ChangeState(State.InReview, null);
        await ctx.SaveChangesAsync(ct);

        (_root, _child, _grandchild, _done, _ownCancel) = (root.Id, child.Id, grandchild.Id, done.Id, ownCancel.Id);
    }

    [Fact]
    public async Task Cancel_cascades_to_open_descendants_and_leaves_closed_ones()
    {
        await Edit(_root, State.Canceled);

        var all = await States();
        all[_child].ShouldBe((State.Canceled, _root, State.Ongoing));
        all[_grandchild].ShouldBe((State.Canceled, _root, State.InReview));
        all[_done].ShouldBe((State.Completed, null, null));
        all[_ownCancel].ShouldBe((State.Canceled, null, null));
    }

    [Fact]
    public async Task Reopen_restores_what_the_cancel_canceled_and_nothing_else()
    {
        await Edit(_root, State.Canceled);
        (await States())[_grandchild].State.ShouldBe(State.Canceled);
        await Edit(_root, State.Ongoing);

        var all = await States();
        all[_root].State.ShouldBe(State.Ongoing);
        all[_child].ShouldBe((State.Ongoing, null, null));
        all[_grandchild].ShouldBe((State.InReview, null, null));
        all[_done].ShouldBe((State.Completed, null, null));
        all[_ownCancel].ShouldBe((State.Canceled, null, null));
    }

    [Fact]
    public async Task A_cascaded_descendant_cannot_be_reopened_on_its_own()
    {
        await Edit(_root, State.Canceled);

        await Should.ThrowAsync<AncestorCanceledException>(() => Edit(_child, State.Ongoing));
        (await States())[_child].State.ShouldBe(State.Canceled);
    }

    [Fact]
    public async Task One_correlation_records_the_cascade_visibly_with_the_note_on_the_root()
    {
        await Edit(_root, State.Canceled, note: "The task isn't needed any more.");

        await using var read = CreateContext();
        var log = await read.ChangeLog.ToListAsync(TestContext.Current.CancellationToken);
        log.Select(e => e.CorrelationId).Distinct().Count().ShouldBe(1);

        var grandchild = log.Single(e => e.AssignmentId == _grandchild && e.Kind == AssignmentChangeKind.CanceledByAncestor);
        grandchild.IsSystemGenerated.ShouldBeFalse();
        grandchild.Fields.ShouldContain(f => f.Field == AuditFieldKeys.Ancestor && f.To == "7 26 001" && f.ToLabel == "Root");
        grandchild.Fields.ShouldContain(f => f.Field == AuditFieldKeys.State && f.From == "InReview" && f.To == "Canceled");

        // The parents' record of their sub-tasks comes along too.
        log.ShouldContain(e => e.AssignmentId == _root && e.Kind == AssignmentChangeKind.SubAssignmentCanceled);
        log.ShouldContain(e => e.AssignmentId == _child && e.Kind == AssignmentChangeKind.SubAssignmentCanceled);

        log.Where(e => e.Note != null).ShouldHaveSingleItem().AssignmentId.ShouldBe(_root);
    }

    [Fact]
    public async Task The_root_notice_counts_the_cascade_and_a_cascade_notice_lists_the_tasks()
    {
        await Edit(_root, State.Canceled);

        await using var read = CreateContext();
        var outbox = await read.Set<OutboxMessage>().ToListAsync(TestContext.Current.CancellationToken);

        var edited = outbox.Where(m => m.Type == AssignmentEditedNotification.MessageType).ShouldHaveSingleItem();
        edited.Payload.ShouldContain($"\"assignmentId\":{_root},");
        edited.Payload.ShouldContain("\"cascadedCount\":2");
        edited.Payload.ShouldContain("\"cascadeCanceled\":true");

        var cascade = outbox.Where(m => m.Type == AssignmentCascadeNotification.MessageType).ShouldHaveSingleItem();
        cascade.Payload.ShouldContain($"\"ancestorId\":{_root},");
        cascade.Payload.ShouldContain(_child.ToString());
        cascade.Payload.ShouldContain(_grandchild.ToString());
    }

    private async Task Edit(int id, State state, string note = "")
    {
        await using var read = CreateContext();
        var from = await read.Assignments.Where(x => x.Id == id).Select(x => x.State).SingleAsync(TestContext.Current.CancellationToken);
        var request = new PatchAssignmentRequest
        {
            State = new((AssignmentState)(int)from, (AssignmentState)(int)state),
            Note = note,
        };
        await InlineEdits.SendAsync(Fixture.ConnectionString, _owner, new PatchAssignmentCommand(id, request));
    }

    private async Task<Dictionary<int, (State State, int? By, State? Before)>> States()
    {
        await using var read = CreateContext();
        return await read.Assignments.ToDictionaryAsync(
            x => x.Id, x => (x.State, x.CanceledByAncestorId, x.StateBeforeAncestorCancel), TestContext.Current.CancellationToken);
    }

    private Assignment Node(RelayContext ctx, int departmentId, int? parentId, string path, string code, string name)
    {
        var a = Assignment.Create(_owner, name, "", 2026, 0, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        ctx.Assignments.Add(a);
        return a;
    }
}
