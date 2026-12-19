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

public sealed class ReviewNotificationOutboxTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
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
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 100, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        a.AssignCode("1 26 001");
        a.SetPrimaryDepartment(department.Id);
        ctx.Assignments.Add(a);
        await ctx.SaveChangesAsync();
        _assignmentId = a.Id;
    }

    private RelayContext CreateAuditingContext(Guid authenticatedUser, string? note = null)
    {
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(authenticatedUser);
        var interceptor = new AuditSaveChangesInterceptor(currentUser, new AuditContext { Note = note });

        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(interceptor)
            .Options;
        return new RelayContext(options);
    }

    [Fact]
    public async Task SubmitForReview_WritesReviewSubmittedOutboxMessage_AndNoEditNotice()
    {
        var actor = Guid.NewGuid();
        await using (var ctx = CreateAuditingContext(actor))
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.SubmitForReview();
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var message = await read.Set<OutboxMessage>()
            .SingleAsync(m => m.Type == AssignmentReviewSubmittedNotification.MessageType, TestContext.Current.CancellationToken);
        var payload = JsonSerializer.Deserialize<AssignmentReviewSubmittedNotification>(message.Payload, JsonOptions)!;
        payload.AssignmentId.ShouldBe(_assignmentId);
        payload.ActorGuid.ShouldBe(actor);

        (await read.Set<OutboxMessage>().AnyAsync(m => m.Type == AssignmentEditedNotification.MessageType,
            TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task Reject_WritesReviewRejectedOutboxMessage()
    {
        var actor = Guid.NewGuid();
        await using (var ctx = CreateAuditingContext(actor))
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.Reject();
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var message = await read.Set<OutboxMessage>()
            .SingleAsync(m => m.Type == AssignmentReviewRejectedNotification.MessageType, TestContext.Current.CancellationToken);
        var payload = JsonSerializer.Deserialize<AssignmentReviewRejectedNotification>(message.Payload, JsonOptions)!;
        payload.AssignmentId.ShouldBe(_assignmentId);
        payload.ActorGuid.ShouldBe(actor);
    }

    /// <summary>
    /// A note is cleaned where it is stored: History, the report and
    /// the mails all read the stored copy, so none of them may get the raw HTML.
    /// </summary>
    [Fact]
    public async Task The_note_is_stored_and_sent_sanitized()
    {
        const string note = "<p>Sent back <b>to complete</b><script>alert(1)</script><img src=x onerror=alert(1)></p>";
        await using (var ctx = CreateAuditingContext(Guid.NewGuid(), note))
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.Reject();
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var stored = (await read.ChangeLog.Where(e => e.Note != null).ToListAsync(TestContext.Current.CancellationToken))
            .ShouldHaveSingleItem().Note!;
        var message = await read.Set<OutboxMessage>()
            .SingleAsync(m => m.Type == AssignmentReviewRejectedNotification.MessageType, TestContext.Current.CancellationToken);
        var sent = JsonSerializer.Deserialize<AssignmentReviewRejectedNotification>(message.Payload, JsonOptions)!.Note!;

        foreach (var text in new[] { stored, sent })
        {
            text.ShouldContain("<b>to complete</b>");
            text.ShouldNotContain("<script");
            text.ShouldNotContain("onerror");
        }
    }
}
