using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Jobs;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Validation;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Infra.Persistence;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// Inline editing on the detail page: each change names only its own
/// field, so two people changing different things never collide; the same field changed from an
/// old value is a conflict carrying the current one. Quick edits by one person go out as one mail.
/// </summary>
public sealed class InlineEditTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Guid _avery = Guid.NewGuid();
    private readonly Guid _pat = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();
    private readonly DateTime _due = new(2026, 12, 31);
    private int _id, _sectionA, _sectionB, _foreignSection;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "U", Abbreviation = "U" };
        var other = new Department { Code = 8, DepartmentName = "Other", Abbreviation = "O" };
        ctx.Departments.AddRange(department, other);
        ctx.People.AddRange(new Person { GUID = _avery }, new Person { GUID = _pat }, new Person { GUID = _solver });
        await ctx.SaveChangesAsync(Ct);

        var a = new Section { Name = "A", DepartmentId = department.Id };
        var b = new Section { Name = "B", DepartmentId = department.Id };
        var foreign = new Section { Name = "Other", DepartmentId = other.Id };
        ctx.Sections.AddRange(a, b, foreign);
        await ctx.SaveChangesAsync(Ct);

        var task = Assignment.Create(_avery, "Task", "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), _due, 0, DateTime.UtcNow, responsibleGuid: _avery);
        task.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        task.AssignCode("7 26 001");
        task.SetPrimaryDepartment(department.Id);
        task.AddSection(a);
        task.AssignPerson(_solver, Relationship.Solver, "Solver");
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(Ct);

        (_id, _sectionA, _sectionB, _foreignSection) = (task.Id, a.Id, b.Id, foreign.Id);
    }

    [Fact]
    public async Task One_changes_the_due_date_while_another_adds_a_person_both_are_kept()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(7))));
        await Send(_pat, new AddAssignmentPersonCommand(_id, _pat, Relationship.Informed));

        var a = await Load();
        a.DateOfExpectedCompletion.Date.ShouldBe(_due.AddDays(7));
        a.AssignmentPeople.ShouldContain(p => p.PersonGuid == _pat && p.Relationship == Relationship.Informed);
    }

    [Fact]
    public async Task Both_change_the_due_date_from_the_same_value_the_second_gets_the_first_ones()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(7))));

        var conflict = await Should.ThrowAsync<AssignmentFieldConflictException>(
            () => Send(_pat, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(14)))));

        conflict.Current.Keys.ShouldBe(["dateOfExpectedCompletion"]);
        ((DateTime)conflict.Current["dateOfExpectedCompletion"]!).Date.ShouldBe(_due.AddDays(7));
        (await Load()).DateOfExpectedCompletion.Date.ShouldBe(_due.AddDays(7));
    }

    [Fact]
    public async Task The_same_change_made_twice_is_no_conflict()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(7))));
        await Send(_pat, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(7))));

        (await Load()).DateOfExpectedCompletion.Date.ShouldBe(_due.AddDays(7));
    }

    [Fact]
    public async Task A_conflict_on_one_field_saves_none_of_the_request()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Name = new("Task", "New name") }));

        await Should.ThrowAsync<AssignmentFieldConflictException>(() => Send(_pat, new PatchAssignmentCommand(_id,
            new PatchAssignmentRequest { Name = new("Task", "Other"), DateOfExpectedCompletion = new(_due, _due.AddDays(3)) })));

        var a = await Load();
        (a.Name, a.DateOfExpectedCompletion.Date).ShouldBe(("New name", _due));
    }

    [Fact]
    public async Task Each_edit_returns_the_new_version()
    {
        var before = (await Load()).RowVersion;

        var after = await Send(_avery, new AddAssignmentTagCommand(_id, "Budget"));

        after.ShouldNotBe(before);
        (await Load()).RowVersion.ShouldBe(after);
    }

    [Fact]
    public async Task The_due_date_stays_after_the_start()
    {
        var refused = await Should.ThrowAsync<ValidationException>(
            () => Send(_avery, new PatchAssignmentCommand(_id, Due(_due, new DateTime(2025, 12, 1)))));

        refused.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(AssignmentRules.DueBeforeStart);
    }

    [Fact]
    public async Task Canceling_and_reopening_is_the_only_state_change()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, State(AssignmentState.Ongoing, AssignmentState.Canceled)));
        (await Load()).State.ShouldBe(Core.Domain.Enums.State.Canceled);

        var refused = await Should.ThrowAsync<ValidationException>(
            () => Send(_avery, new PatchAssignmentCommand(_id, State(AssignmentState.Canceled, AssignmentState.Completed))));
        refused.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(AssignmentRules.StateByReview);

        await Send(_avery, new PatchAssignmentCommand(_id, State(AssignmentState.Canceled, AssignmentState.Ongoing)));
        (await Load()).State.ShouldBe(Core.Domain.Enums.State.Ongoing);
    }

    [Fact]
    public async Task A_person_holds_one_role_and_the_last_solver_can_only_be_replaced()
    {
        await Send(_avery, new AddAssignmentPersonCommand(_id, _pat, Relationship.Coworker));

        (await Should.ThrowAsync<ValidationException>(
                () => Send(_avery, new AddAssignmentPersonCommand(_id, _pat, Relationship.Informed))))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.OneRolePerPerson);
        (await Should.ThrowAsync<ValidationException>(
                () => Send(_avery, new AddAssignmentPersonCommand(_id, _avery, Relationship.Solver))))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.SolverIsSet);
        (await Should.ThrowAsync<ValidationException>(
                () => Send(_avery, new RemoveAssignmentPersonCommand(_id, _solver, Relationship.Solver))))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.SolverRequired);

        await Send(_avery, new SetAssignmentSolverCommand(_id, _avery));

        var solvers = (await Load()).AssignmentPeople.Where(p => p.Relationship == Relationship.Solver).Select(p => p.PersonGuid);
        solvers.ShouldBe([_avery]);
    }

    [Fact]
    public async Task Tags_are_added_once_in_lower_case_and_removed_by_id()
    {
        await Send(_avery, new AddAssignmentTagCommand(_id, " Budget "));
        await Send(_avery, new AddAssignmentTagCommand(_id, "budget"));

        var tag = (await Load()).Tags.ShouldHaveSingleItem();
        tag.Name.ShouldBe("budget");

        await Send(_avery, new RemoveAssignmentTagCommand(_id, tag.Id));
        (await Load()).Tags.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sections_come_from_the_tasks_departments_and_the_last_one_stays()
    {
        (await Should.ThrowAsync<ValidationException>(() => Send(_avery, new AddAssignmentSectionCommand(_id, _foreignSection))))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.SectionOutsideDepartments);
        (await Should.ThrowAsync<ValidationException>(() => Send(_avery, new RemoveAssignmentSectionCommand(_id, _sectionA))))
            .Errors.Single().ErrorMessage.ShouldBe(AssignmentRules.SectionRequired);

        await Send(_avery, new AddAssignmentSectionCommand(_id, _sectionB));
        await Send(_avery, new RemoveAssignmentSectionCommand(_id, _sectionA));

        (await Load()).Sections.Select(c => c.Id).ShouldBe([_sectionB]);
    }

    [Fact]
    public async Task Five_quick_changes_by_one_person_are_one_waiting_mail_listing_all_five()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Name = new("Task", "Task 2") }));
        await Send(_avery, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(7))));
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { PercentFinished = new(0, 40) }));
        await Send(_avery, new AddAssignmentPersonCommand(_id, _pat, Relationship.Informed));
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Description = new("", "<p>Description</p>") }));

        var mail = (await EditMails()).ShouldHaveSingleItem();
        mail.NotBeforeUtc.ShouldNotBeNull().ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(4));
        var n = JsonSerializer.Deserialize<AssignmentEditedNotification>(mail.Payload, Json)!;
        n.Changes!.Select(c => c.Field).ShouldBe(["Name", "DateOfExpectedCompletion", "PercentFinished", "Informed", "Description"]);
        n.AddedPeople.ShouldBe([new PersonRelationChange(_pat, Relationship.Informed)]);
    }

    [Fact]
    public async Task Another_persons_change_is_a_mail_of_its_own()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Name = new("Task", "Task 2") }));
        await Send(_pat, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(7))));

        (await EditMails()).Count.ShouldBe(2);
    }

    [Fact]
    public async Task With_no_wait_configured_each_change_goes_out_at_once()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Name = new("Task", "Task 2") }), coalesceSeconds: 0);
        await Send(_avery, new PatchAssignmentCommand(_id, Due(_due, _due.AddDays(7))), coalesceSeconds: 0);

        var mails = await EditMails();
        mails.Count.ShouldBe(2);
        mails.ShouldAllBe(m => m.NotBeforeUtc == null);
    }

    [Fact]
    public async Task A_change_that_changes_nothing_writes_nothing()
    {
        var before = (await Load()).RowVersion;

        var after = await Send(_avery, new PatchAssignmentCommand(_id, Due(_due, _due)));

        after.ShouldBe(before);
        (await EditMails()).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_outbox_job_holds_a_waiting_mail_and_drops_one_with_nothing_left_to_tell()
    {
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Name = new("Task", "Task 2") }));
        await Send(_avery, new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Name = new("Task 2", "Task") }));
        var notifier = Substitute.For<IAssignmentEditedNotifier>();

        await ProcessOutbox(notifier);
        (await EditMails()).ShouldHaveSingleItem().ProcessedAtUtc.ShouldBeNull();

        await using (var ctx = CreateContext())
            await ctx.Outbox.ExecuteUpdateAsync(s => s.SetProperty(m => m.NotBeforeUtc, DateTime.UtcNow.AddSeconds(-1)), Ct);
        await ProcessOutbox(notifier);

        (await EditMails()).ShouldHaveSingleItem().ProcessedAtUtc.ShouldNotBeNull();
        await notifier.DidNotReceiveWithAnyArgs().NotifyAsync(default!, default);
    }

    private async Task ProcessOutbox(IAssignmentEditedNotifier notifier)
    {
        await using var ctx = CreateContext();
        await new OutboxProcessor(ctx, notifier, Substitute.For<IEmailNotificationService>(),
            Substitute.For<ICurrentDispatchContext>(), NullLogger<OutboxProcessor>.Instance).ProcessPendingAsync(Ct);
    }

    private PatchAssignmentRequest Due(DateTime from, DateTime to) => new() { DateOfExpectedCompletion = new(from, to) };

    private static PatchAssignmentRequest State(AssignmentState from, AssignmentState to) => new() { State = new(from, to) };

    private async Task<List<OutboxMessage>> EditMails()
    {
        await using var read = CreateContext();
        return await read.Outbox.Where(m => m.Type == AssignmentEditedNotification.MessageType).ToListAsync(Ct);
    }

    private async Task<Assignment> Load()
    {
        await using var read = CreateContext();
        return await read.Assignments.AsNoTracking()
            .Include(a => a.AssignmentPeople).Include(a => a.Tags).Include(a => a.Sections)
            .SingleAsync(a => a.Id == _id, Ct);
    }

    private Task<byte[]> Send(Guid actor, object command, int coalesceSeconds = 300)
        => InlineEdits.SendAsync(Fixture.ConnectionString, actor, command, coalesceSeconds);
}
