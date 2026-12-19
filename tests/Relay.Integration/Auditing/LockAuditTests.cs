using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Auditing;

/// <summary>
/// Oversight rests on two backstops: super-admins keep visibility, and every lock and unlock is
/// audited. This covers the second one - and confirms neither raises an edit notification, since
/// telling the parent chain would defeat the case the lock exists for.
/// </summary>
public sealed class LockAuditTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private int _assignmentId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 1, DepartmentName = "Primary", Abbreviation = "P" };
        var creator = Guid.NewGuid();
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = creator });
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

        var a = Assignment.Create(creator, "Name", "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        a.AssignCode("1 26 001");
        a.SetPrimaryDepartment(department.Id);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        _assignmentId = a.Id;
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

    [Fact]
    public async Task Lock_WritesALockedChangeLogEntry_AndNoEditNotice()
    {
        var actor = Guid.NewGuid();
        await using (var ctx = CreateAuditingContext(actor))
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.Lock(actor, DateTime.UtcNow);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();

        var entry = await read.ChangeLog.SingleAsync(
            e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.Kind.ShouldBe(AssignmentChangeKind.Locked);
        entry.ActorGuid.ShouldBe(actor);
        entry.Fields.ShouldContain(f => f.Field == AuditFieldKeys.Lock && f.To == actor.ToString());

        (await read.Set<OutboxMessage>().AnyAsync(
            m => m.Type == AssignmentEditedNotification.MessageType, TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task Unlock_WritesAnUnlockedChangeLogEntry_AndNoEditNotice()
    {
        var locker = Guid.NewGuid();
        var lockedAt = new DateTime(2026, 9, 1, 8, 0, 0, DateTimeKind.Utc);

        await using (var ctx = CreateContext())
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.Lock(locker, lockedAt);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var unlocker = Guid.NewGuid();
        await using (var ctx = CreateAuditingContext(unlocker))
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.Unlock(unlocker, DateTime.UtcNow);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();

        var entry = await read.ChangeLog.SingleAsync(
            e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.Kind.ShouldBe(AssignmentChangeKind.Unlocked);
        entry.ActorGuid.ShouldBe(unlocker);
        entry.Fields.ShouldContain(f => f.Field == AuditFieldKeys.Lock && f.From == lockedAt.ToString("o"));

        (await read.Set<OutboxMessage>().AnyAsync(
            m => m.Type == AssignmentEditedNotification.MessageType, TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }
}
