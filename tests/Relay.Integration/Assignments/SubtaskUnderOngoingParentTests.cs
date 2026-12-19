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
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Validation;
using Relay.Core.Features.Auditing;
using Relay.Core.Common.Security;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// a sub-task is added, or reopened, only while its parent is
/// Ongoing, and Approve refuses while a sub-task is open.
/// </summary>
public sealed class SubtaskUnderOngoingParentTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _owner = Guid.NewGuid();
    private int _department;
    private int _inReview, _completed, _canceled, _reviewedWithOpenChild, _ownCanceledChild, _completedChild;

    // /1/ InReview, /2/ Completed, /3/ Canceled, /4/ InReview with an Ongoing child,
    // /5/ InReview with a child canceled on its own (/5/1/) and a Completed child at 100 % (/5/2/).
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

        var inReview = Node(null, "/1/", "7 26 001", State.InReview);
        var completed = Node(null, "/2/", "7 26 002", State.Completed);
        var canceled = Node(null, "/3/", "7 26 003", State.Canceled);
        var withOpenChild = Node(null, "/4/", "7 26 004", State.InReview);
        var withClosedChildren = Node(null, "/5/", "7 26 005", State.InReview);
        ctx.Assignments.AddRange(inReview, completed, canceled, withOpenChild, withClosedChildren);
        await ctx.SaveChangesAsync(ct);

        var openChild = Node(withOpenChild.Id, "/4/1/", "7 26 004 01", State.Ongoing);
        var ownCanceled = Node(withClosedChildren.Id, "/5/1/", "7 26 005 01", State.Canceled);
        var completedChild = Node(withClosedChildren.Id, "/5/2/", "7 26 005 02", State.Completed, percent: 100);
        ctx.Assignments.AddRange(openChild, ownCanceled, completedChild);
        await ctx.SaveChangesAsync(ct);

        (_inReview, _completed, _canceled, _reviewedWithOpenChild, _ownCanceledChild, _completedChild) =
            (inReview.Id, completed.Id, canceled.Id, withOpenChild.Id, ownCanceled.Id, completedChild.Id);
    }

    [Fact]
    public async Task A_sub_task_cannot_be_created_under_a_parent_in_review_or_completed()
    {
        await Should.ThrowAsync<ParentNotOngoingException>(() => CreateUnder(_inReview));
        await Should.ThrowAsync<ParentNotOngoingException>(() => CreateUnder(_completed));
    }

    [Fact]
    public async Task A_sub_task_under_a_canceled_parent_is_still_an_ancestor_canceled_refusal()
        => await Should.ThrowAsync<AncestorCanceledException>(() => CreateUnder(_canceled));

    [Fact]
    public async Task Approving_a_parent_with_an_open_sub_task_is_refused_and_it_stays_in_review()
    {
        await Should.ThrowAsync<OpenChildrenException>(() => Review(_reviewedWithOpenChild, ReviewAction.Approve));

        await using var read = CreateContext();
        (await read.Assignments.Where(a => a.Id == _reviewedWithOpenChild).Select(a => a.State).SingleAsync(TestContext.Current.CancellationToken))
            .ShouldBe(State.InReview);
    }

    [Fact]
    public async Task Reopening_a_sub_task_canceled_on_its_own_under_a_parent_in_review_is_refused_on_state()
    {
        var error = await Should.ThrowAsync<ValidationException>(() => Patch(_ownCanceledChild, new PatchAssignmentRequest
        {
            State = new(AssignmentState.Canceled, AssignmentState.Ongoing),
        }));

        error.Errors.Select(e => (e.PropertyName, e.ErrorMessage))
            .ShouldContain(e => e.ErrorMessage == AssignmentRules.ParentNotOngoing);
    }

    [Fact]
    public async Task Lowering_a_completed_sub_tasks_percent_under_a_parent_in_review_is_refused_on_percentFinished()
    {
        var error = await Should.ThrowAsync<ValidationException>(() => Patch(_completedChild, new PatchAssignmentRequest
        {
            PercentFinished = new(100, 50),
        }));

        error.Errors.ShouldContain(e => e.ErrorMessage == AssignmentRules.ParentNotOngoing);
    }

    private Task CreateUnder(int parentId)
    {
        var request = new CreateAssignmentRequest { ParentId = parentId, Name = "Sub-task", Year = 2026 };
        return Run(ctx => Handler(ctx).Handle(
            new CreateAssignmentCommand(request, _owner.ToString(), IsAdmin: true, AllowBackdatedTaskDays: 0),
            TestContext.Current.CancellationToken));
    }

    private async Task Review(int id, ReviewAction action)
    {
        byte[] rowVersion;
        await using (var read = CreateContext())
            rowVersion = await read.Assignments.Where(a => a.Id == id).Select(a => a.RowVersion).SingleAsync(TestContext.Current.CancellationToken);

        await Run(ctx =>
        {
            var handler = new ReviewAssignmentHandler(Uow(ctx), Substitute.For<ICurrentUserAccessor>(), Substitute.For<IAuditContext>());
            return handler.Handle(
                new ReviewAssignmentCommand(new ReviewAssignmentRequest { Id = id, Action = action, RowVersion = rowVersion }, _owner.ToString()),
                TestContext.Current.CancellationToken);
        });
    }

    private Task Patch(int id, PatchAssignmentRequest request)
        => InlineEdits.SendAsync(Fixture.ConnectionString, _owner, new PatchAssignmentCommand(id, request));

    private async Task Run<T>(Func<RelayContext, Task<T>> action)
    {
        await using var ctx = CreateContext();
        await action(ctx);
    }

    private static CreateAssignmentHandler Handler(RelayContext ctx)
    {
        var uow = Uow(ctx);
        return new CreateAssignmentHandler(uow, new AssignmentDomainService(uow), Substitute.For<ICurrentUserAccessor>(), Substitute.For<IAuditContext>());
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

    private Assignment Node(int? parentId, string path, string code, State state, int percent = 0)
    {
        var a = Assignment.Create(_owner, "Task", "", 2026, parentId is null ? 1 : 2, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), percent, DateTime.UtcNow, responsibleGuid: _owner);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_department);
        if (state != State.Ongoing)
            a.ChangeState(state, state == State.InReview ? null : new DateTime(2026, 6, 1));
        return a;
    }
}
