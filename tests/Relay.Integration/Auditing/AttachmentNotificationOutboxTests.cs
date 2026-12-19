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

public sealed class AttachmentNotificationOutboxTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private int _assignmentId;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        var department = new Department { Code = 1, DepartmentName = "U", Abbreviation = "U" };
        var creator = Guid.NewGuid();
        ctx.Departments.Add(department);
        ctx.People.Add(new Person { GUID = creator });
        await ctx.SaveChangesAsync();

        var a = Assignment.Create(creator, "Name", "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        a.AssignCode("1 26 001");
        a.SetPrimaryDepartment(department.Id);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync();
        _assignmentId = a.Id;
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

    [Fact]
    public async Task AttachmentAdded_WritesAttachmentAddedOutboxMessage_AndNoEditNotice()
    {
        var (ctx, audit) = CreateAuditingContext(Guid.NewGuid());
        await using (ctx)
        {
            audit.Actor = Guid.NewGuid();
            audit.Raise(new AttachmentAdded(_assignmentId, "report.pdf"));
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var message = await read.Set<OutboxMessage>()
            .SingleAsync(m => m.Type == AttachmentAddedNotification.MessageType, TestContext.Current.CancellationToken);
        var payload = JsonSerializer.Deserialize<AttachmentAddedNotification>(message.Payload, JsonOptions)!;
        payload.AssignmentId.ShouldBe(_assignmentId);
        payload.FileName.ShouldBe("report.pdf");

        (await read.Set<OutboxMessage>().AnyAsync(m => m.Type == AssignmentEditedNotification.MessageType,
            TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }
}
