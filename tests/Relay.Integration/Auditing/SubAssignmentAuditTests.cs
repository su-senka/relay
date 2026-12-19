using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Auditing;

/// <summary>
/// A sub-task being completed, canceled or reopened is recorded on its parent with the child's
/// code and name, as a person's change, not a system one.
/// None of them mails anyone.
/// </summary>
public sealed class SubAssignmentAuditTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private int _parentId;
    private int _childId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 1, DepartmentName = "Primary", Abbreviation = "P" };
        var creator = Guid.NewGuid();
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = creator });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        var parent = Assignment.Create(creator, "Parent", "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        parent.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        parent.AssignCode("1 26 001");
        parent.SetPrimaryDepartment(department.Id);
        ctx.Assignments.Add(parent);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        var child = Assignment.Create(creator, "Sub-task A", "", 2026, 1, parent.Id, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        child.AssignHierarchyPath(HierarchyId.Parse("/1/1/"));
        child.AssignCode("1 26 001/1");
        child.SetPrimaryDepartment(department.Id);
        ctx.Assignments.Add(child);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        _parentId = parent.Id;
        _childId = child.Id;
    }

    private RelayContext CreateAuditingContext(Guid actor)
    {
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(actor);
        var interceptor = new AuditSaveChangesInterceptor(currentUser, new AuditContext());

        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(interceptor)
            .Options;
        return new RelayContext(options);
    }

    private async Task OnChild(Action<Assignment> change)
    {
        await using var ctx = CreateAuditingContext(Guid.NewGuid());
        var child = await ctx.Assignments.SingleAsync(x => x.Id == _childId, TestContext.Current.CancellationToken);
        change(child);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<AssignmentChangeLogEntry>> ParentLog()
    {
        await using var read = CreateContext();
        return await read.ChangeLog
            .Where(e => e.AssignmentId == _parentId)
            .OrderBy(e => e.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ApprovingASubTask_RecordsSubAssignmentCompletedOnTheParent()
    {
        await OnChild(c => c.Approve(DateTime.UtcNow));

        var entry = (await ParentLog()).ShouldHaveSingleItem();
        entry.Kind.ShouldBe(AssignmentChangeKind.SubAssignmentCompleted);
        entry.IsSystemGenerated.ShouldBeFalse();
        entry.Fields.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            f => f.Field.ShouldBe(AuditFieldKeys.SubAssignment),
            f => f.To.ShouldBe("1 26 001/1"),
            f => f.ToLabel.ShouldBe("Sub-task A"));
    }

    [Fact]
    public async Task CancelingThenReopeningASubTask_RecordsBothOnTheParent_AndMailsNobody()
    {
        await OnChild(c => c.TransitionTo(State.Canceled, DateTime.UtcNow));
        await OnChild(c => c.TransitionTo(State.Ongoing, DateTime.UtcNow));

        (await ParentLog()).Select(e => e.Kind).ShouldBe(
            [AssignmentChangeKind.SubAssignmentCanceled, AssignmentChangeKind.SubAssignmentReopened]);

        await using var read = CreateContext();
        (await read.Set<OutboxMessage>().AnyAsync(
            m => m.Type == AssignmentEditedNotification.MessageType && m.Payload.Contains($"\"assignmentId\":{_parentId},"),
            TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task SendingASubTaskForReview_IsTheChildsOwnBusiness()
    {
        await OnChild(c => c.SubmitForReview());
        await OnChild(c => c.Reject());

        (await ParentLog()).ShouldBeEmpty();
    }

    [Fact]
    public async Task ATopLevelStateChange_RecordsNothingElsewhere()
    {
        await using (var ctx = CreateAuditingContext(Guid.NewGuid()))
        {
            var parent = await ctx.Assignments.SingleAsync(x => x.Id == _parentId, TestContext.Current.CancellationToken);
            parent.TransitionTo(State.Canceled, DateTime.UtcNow);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        (await read.ChangeLog.Where(e => e.AssignmentId != _parentId).CountAsync(TestContext.Current.CancellationToken))
            .ShouldBe(0);
        (await ParentLog()).ShouldHaveSingleItem().Kind.ShouldBe(AssignmentChangeKind.Canceled);
    }
}
