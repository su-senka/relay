using System.Text.Json;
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

public sealed class ShareAuditTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private int _assignmentId;
    private int _primaryDepartmentId;
    private int _otherDepartmentId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var primary = new Department { Code = 1, DepartmentName = "Primary", Abbreviation = "P" };
        var other = new Department { Code = 2, DepartmentName = "Other", Abbreviation = "O" };
        var creator = Guid.NewGuid();
        ctx.Departments.AddRange(primary, other);
        ctx.People.Add(new Person { GUID = creator });
        await ctx.SaveChangesAsync();
        _primaryDepartmentId = primary.Id;
        _otherDepartmentId = other.Id;

        var a = Assignment.Create(creator, "Name", "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        a.AssignCode("1 26 001");
        a.SetPrimaryDepartment(primary.Id);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync();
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
    public async Task Share_WritesSharedChangeLogEntry_AndNoEditNotice()
    {
        var actor = Guid.NewGuid();
        await using (var ctx = CreateAuditingContext(actor))
        {
            var a = await ctx.Assignments.Include(x => x.AssignmentDepartments).SingleAsync(x => x.Id == _assignmentId,
                TestContext.Current.CancellationToken);
            a.Share(_otherDepartmentId, "Other");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var entry = await read.ChangeLog.SingleAsync(e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.Kind.ShouldBe(AssignmentChangeKind.Shared);
        entry.ActorGuid.ShouldBe(actor);
        entry.Fields.ShouldContain(f =>
            f.Field == AuditFieldKeys.Department && f.To == _otherDepartmentId.ToString() && f.ToLabel == "Other");

        (await read.Set<OutboxMessage>().AnyAsync(m => m.Type == AssignmentEditedNotification.MessageType,
            TestContext.Current.CancellationToken))
            .ShouldBeFalse();

        var message = await read.Set<OutboxMessage>()
            .SingleAsync(m => m.Type == AssignmentSharedNotification.MessageType, TestContext.Current.CancellationToken);
        var payload = JsonSerializer.Deserialize<AssignmentSharedNotification>(message.Payload, JsonOptions)!;
        payload.AssignmentId.ShouldBe(_assignmentId);
        payload.DepartmentId.ShouldBe(_otherDepartmentId);
    }

    [Fact]
    public async Task Unshare_WritesUnsharedChangeLogEntry_AndRemovesTheDepartment()
    {
        await using (var ctx = CreateAuditingContext(Guid.NewGuid()))
        {
            var a = await ctx.Assignments.Include(x => x.AssignmentDepartments).SingleAsync(x => x.Id == _assignmentId,
                TestContext.Current.CancellationToken);
            a.Share(_otherDepartmentId, "Other");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var actor = Guid.NewGuid();
        await using (var ctx = CreateAuditingContext(actor))
        {
            var a = await ctx.Assignments.Include(x => x.AssignmentDepartments).SingleAsync(x => x.Id == _assignmentId,
                TestContext.Current.CancellationToken);
            a.Unshare(_otherDepartmentId, "Other");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var entry = await read.ChangeLog.SingleAsync(e =>
            e.AssignmentId == _assignmentId && e.Kind == AssignmentChangeKind.Unshared, TestContext.Current.CancellationToken);
        entry.ActorGuid.ShouldBe(actor);
        entry.Fields.ShouldContain(f =>
            f.Field == AuditFieldKeys.Department && f.From == _otherDepartmentId.ToString() && f.FromLabel == "Other");

        var reloaded = await read.Assignments.Include(x => x.AssignmentDepartments).SingleAsync(x => x.Id == _assignmentId,
            TestContext.Current.CancellationToken);
        reloaded.AssignmentDepartments.Select(u => u.DepartmentId).ShouldBe([_primaryDepartmentId]);

        var message = await read.Set<OutboxMessage>()
            .SingleAsync(m => m.Type == AssignmentUnsharedNotification.MessageType, TestContext.Current.CancellationToken);
        var payload = JsonSerializer.Deserialize<AssignmentUnsharedNotification>(message.Payload, JsonOptions)!;
        payload.AssignmentId.ShouldBe(_assignmentId);
        payload.DepartmentId.ShouldBe(_otherDepartmentId);
    }
}
