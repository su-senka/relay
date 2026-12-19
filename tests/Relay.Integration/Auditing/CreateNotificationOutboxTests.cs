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

public sealed class CreateNotificationOutboxTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private int _departmentId;
    private Guid _creator;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 1, DepartmentName = "U", Abbreviation = "U" };
        _creator = Guid.NewGuid();
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = _creator });
        await ctx.SaveChangesAsync();
        _departmentId = department.Id;
    }

    private (RelayContext Ctx, AuditContext Audit) CreateAuditingContext(Guid authenticatedUser)
    {
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(authenticatedUser);
        var audit = new AuditContext();
        var interceptor = new AuditSaveChangesInterceptor(currentUser, audit);

        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(interceptor)
            .Options;
        return (new RelayContext(options), audit);
    }

    private Assignment NewAssignment(string code, string hierarchyPath, int level, int? parentId)
    {
        var a = Assignment.Create(_creator, "Name", "", 2026, level, parentId, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(hierarchyPath));
        a.AssignCode(code);
        a.SetPrimaryDepartment(_departmentId);
        return a;
    }

    [Fact]
    public async Task Create_WritesCreatedOutboxMessage_AndNoEditNotice()
    {
        int newId;
        var (ctx, audit) = CreateAuditingContext(_creator);
        await using (ctx)
        {
            var a = NewAssignment("1 26 001", "/1/", 1, null);
            ctx.Assignments.Add(a);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            newId = a.Id;

            audit.Actor = _creator;
            audit.Raise(new AssignmentCreated(newId, a.Code, a.Name));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var message = await read.Set<OutboxMessage>()
            .SingleAsync(m => m.Type == AssignmentCreatedNotification.MessageType, TestContext.Current.CancellationToken);
        var payload = JsonSerializer.Deserialize<AssignmentCreatedNotification>(message.Payload, JsonOptions)!;
        payload.AssignmentId.ShouldBe(newId);

        (await read.Set<OutboxMessage>().AnyAsync(m => m.Type == AssignmentEditedNotification.MessageType,
            TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task ChildCreation_EmitsOneCreatedNotice_NotOneForTheParentSubAssignmentEntry()
    {
        int childId;
        var (ctx, audit) = CreateAuditingContext(_creator);
        await using (ctx)
        {
            var parent = NewAssignment("1 26 001", "/1/", 1, null);
            ctx.Assignments.Add(parent);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);

            var child = NewAssignment("1 26 001 001", "/1/1/", 2, parent.Id);
            ctx.Assignments.Add(child);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
            childId = child.Id;

            audit.Actor = _creator;
            audit.Raise(new AssignmentCreated(childId, child.Code, child.Name));
            audit.Raise(new SubAssignmentCreated(parent.Id, child.Code, child.Name));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var messages = await read.Set<OutboxMessage>()
            .Where(m => m.Type == AssignmentCreatedNotification.MessageType)
            .ToListAsync(TestContext.Current.CancellationToken);
        messages.Count.ShouldBe(1);
        JsonSerializer.Deserialize<AssignmentCreatedNotification>(messages[0].Payload, JsonOptions)!
            .AssignmentId.ShouldBe(childId);
    }
}
