using FluentValidation;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Validation;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// Task edit: progress and submitting for review, against SQL Server:
/// <list type="bullet">
/// <item>Only the Solver (or their deputy, an admin) sends a task for review — not its creator.</item>
/// <item>Ready for review = Ongoing and at 100 %; a parent only once every sub-task is Completed or Canceled.</item>
/// <item>A parent's % comes from its sub-tasks; an edit may send it back unchanged, not change it.</item>
/// </list>
/// </summary>
public sealed class ReviewSubmitAndProgressRulesTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _solver = Guid.NewGuid();

    private int _parent, _done, _halfway;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var solver = new Person { GUID = _solver };
        ctx.People.AddRange(new Person { GUID = _creator }, solver);
        var department = new Department { Code = 1000, DepartmentName = "Department A", Abbreviation = "A" };
        ctx.Departments.Add(department);
        await ctx.SaveChangesAsync(ct);

        var parent = Node(department.Id, null, "/1/", "1000 26 001", percent: 40);
        var done = Node(department.Id, null, "/2/", "1000 26 002", percent: 100);
        done.AddParticipant(_solver, Relationship.Solver, solver);
        var halfway = Node(department.Id, null, "/3/", "1000 26 003", percent: 50);
        ctx.Assignments.AddRange(parent, done, halfway);
        await ctx.SaveChangesAsync(ct);

        ctx.Assignments.Add(Node(department.Id, parent.Id, "/1/1/", "1000 26 001 01", percent: 40));
        await ctx.SaveChangesAsync(ct);
        (_parent, _done, _halfway) = (parent.Id, done.Id, halfway.Id);
    }

    [Fact]
    public async Task The_creator_who_is_not_the_Solver_cannot_send_it_for_review()
    {
        await using var ctx = CreateContext();
        var authz = new AssignmentAuthorizationService(Uow(ctx));

        (await authz.CanSubmitForReviewAsync(_done, Caller(_creator))).ShouldBeFalse();
        (await authz.CanSubmitForReviewAsync(_done, Caller(_solver))).ShouldBeTrue();
    }

    [Fact]
    public async Task Ready_for_review_means_ongoing_at_100_with_no_ongoing_subtask()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);

        (await ReviewReadiness.CanBeSubmittedAsync(repo, (await ctx.Assignments.FindAsync(_done))!)).ShouldBeTrue();
        (await ReviewReadiness.CanBeSubmittedAsync(repo, (await ctx.Assignments.FindAsync(_halfway))!)).ShouldBeFalse();
        (await ReviewReadiness.CanBeSubmittedAsync(repo, (await ctx.Assignments.FindAsync(_parent))!)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_parent_waits_until_every_subtask_is_completed_or_canceled()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();
        var departmentId = (await ctx.Assignments.FindAsync([_parent], ct))!.PrimaryDepartmentId;
        var parent = Node(departmentId, null, "/4/", "1000 26 004", percent: 100);
        ctx.Assignments.Add(parent);
        await ctx.SaveChangesAsync(ct);

        var completed = Node(departmentId, parent.Id, "/4/1/", "1000 26 004 01", percent: 100);
        completed.ChangeState(State.Completed, new DateTime(2026, 6, 1));
        var inReview = Node(departmentId, parent.Id, "/4/2/", "1000 26 004 02", percent: 100);
        inReview.ChangeState(State.InReview, null);
        ctx.Assignments.AddRange(completed, inReview);
        await ctx.SaveChangesAsync(ct);
        var repo = new AssignmentRepository(ctx);

        (await ReviewReadiness.CanBeSubmittedAsync(repo, parent)).ShouldBeFalse();

        inReview.ChangeState(State.Canceled, new DateTime(2026, 6, 2));
        await ctx.SaveChangesAsync(ct);
        (await ReviewReadiness.CanBeSubmittedAsync(repo, parent)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_parents_percent_is_not_set_by_hand()
    {
        (await PercentErrors(_parent, 60)).ShouldBe([AssignmentRules.PercentFromSubtasks]);
        // Sent unchanged, it is no change at all.
        (await PercentErrors(_parent, await Percent(_parent))).ShouldBeEmpty();
        (await PercentErrors(_halfway, 80)).ShouldBeEmpty();
    }

    private async Task<int> Percent(int id)
    {
        await using var read = CreateContext();
        return await read.Assignments.Where(a => a.Id == id).Select(a => a.PercentFinished).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<IEnumerable<string>> PercentErrors(int id, int percent)
    {
        var command = new PatchAssignmentCommand(id, new PatchAssignmentRequest { PercentFinished = new(await Percent(id), percent) });
        try
        {
            await InlineEdits.SendAsync(Fixture.ConnectionString, _creator, command);
            return [];
        }
        catch (ValidationException e)
        {
            return e.Errors.Select(x => x.ErrorMessage);
        }
    }

    private static IUnitOfWork Uow(RelayContext ctx)
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.PeopleRepository.Returns(new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance));
        return uow;
    }

    private static ClaimsPrincipal Caller(Guid guid) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, guid.ToString("D"))], authenticationType: "Test"));

    private Assignment Node(int departmentId, int? parentId, string path, string code, int percent)
    {
        var assignment = Assignment.Create(
            createdByGuid: _creator,
            name: "Task",
            description: string.Empty,
            year: 2026,
            level: path.Count(c => c == '/') - 2,
            parentId: parentId,
            categoryId: null,
            dateStarted: new DateTime(2026, 1, 1),
            dateOfExpectedCompletion: new DateTime(2026, 12, 31),
            percentFinished: percent,
            dateCreated: new DateTime(2026, 1, 1),
            responsibleGuid: _creator);
        assignment.AssignHierarchyPath(HierarchyId.Parse(path));
        assignment.AssignCode(code);
        assignment.SetPrimaryDepartment(departmentId);
        return assignment;
    }
}
