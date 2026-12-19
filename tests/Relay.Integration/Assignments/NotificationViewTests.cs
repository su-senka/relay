using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// A notification row names its task: the stored message is the mail subject, which has only the
/// code. A deleted task leaves no name behind (the row falls back to the message).
/// </summary>
public sealed class NotificationViewTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _me = Guid.NewGuid();

    [Fact]
    public async Task Rows_carry_the_name_of_a_live_task_and_none_for_a_deleted_one()
    {
        var ct = TestContext.Current.CancellationToken;
        int liveId, deletedId;
        await using (var ctx = CreateContext())
        {
            var department = new Department { Code = 1, DepartmentName = "U", Abbreviation = "U" };
            ctx.Departments.Add(department);
            ctx.People.Add(new Person { GUID = _me });
            await ctx.SaveChangesAsync(ct);
            var live = Task("Annual budget plan", "/1/", "126001", department.Id);
            var deleted = Task("Deleted task", "/2/", "126002", department.Id);
            deleted.SoftDelete(DateTime.UtcNow);
            ctx.Assignments.AddRange(live, deleted);
            await ctx.SaveChangesAsync(ct);
            (liveId, deletedId) = (live.Id, deleted.Id);

            var at = DateTime.UtcNow;
            ctx.Notifications.AddRange(
                Notice(live.Id, "Relay task 1 26 001 - Changed", at),
                Notice(deleted.Id, "Relay task 1 26 002 - Changed", at.AddSeconds(-1)),
                Notice(null, "No task", at.AddSeconds(-2)));
            await ctx.SaveChangesAsync(ct);
        }

        await using var read = CreateContext();
        var repository = new NotificationRepository(read);
        var unread = await repository.GetUnreadAsync(_me);
        var history = await repository.GetHistoryAsync(_me, null, null, 10);

        foreach (var rows in new[] { unread, history })
        {
            rows.Count.ShouldBe(3);
            rows.Single(r => r.AssignmentId == liveId).ShouldSatisfyAllConditions(
                r => r.AssignmentName.ShouldBe("Annual budget plan"),
                r => r.AssignmentCode.ShouldBe("126001"));
            rows.Single(r => r.AssignmentId == deletedId).AssignmentName.ShouldBeNull();
            rows.Single(r => r.AssignmentId == null).AssignmentName.ShouldBeNull();
        }
    }

    private Assignment Task(string name, string path, string code, int departmentId)
    {
        var a = Assignment.Create(_me, name, "<p>Description</p>", 2026, 0, null, null,
            DateTime.Today, DateTime.Today.AddDays(30), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode(code);
        a.SetPrimaryDepartment(departmentId);
        return a;
    }

    private Notification Notice(int? assignmentId, string message, DateTime at) => new()
    {
        UserId = _me,
        Type = NotificationType.AssignmentEdited,
        Message = message,
        AssignmentId = assignmentId,
        CreatedAt = at,
    };
}
