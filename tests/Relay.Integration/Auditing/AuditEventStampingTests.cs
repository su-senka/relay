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

public sealed class AuditEventStampingTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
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

    private (RelayContext Ctx, AuditContext Audit) CreateAuditingContext(Guid? authenticatedUser)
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
    public async Task Interceptor_StampsActorAndTime_OntoRaisedEvent()
    {
        var authenticatedUser = Guid.NewGuid();
        var before = DateTime.UtcNow.AddSeconds(-5);

        var (ctx, _) = CreateAuditingContext(authenticatedUser);
        await using (ctx)
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.Rename("Renamed");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var entry = await read.ChangeLog.SingleAsync(e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.Kind.ShouldBe(AssignmentChangeKind.Renamed);
        entry.ActorGuid.ShouldBe(authenticatedUser);
        entry.OccurredAtUtc.ShouldBeGreaterThan(before);
        entry.Fields.ShouldContain(f => f.Field == AuditFieldKeys.Name && f.From == "Name" && f.To == "Renamed");
    }

    [Fact]
    public async Task Interceptor_PrefersAuditContextActor_OverAuthenticatedUser()
    {
        var authenticatedUser = Guid.NewGuid();
        var requestAuthor = Guid.NewGuid();

        var (ctx, audit) = CreateAuditingContext(authenticatedUser);
        await using (ctx)
        {
            audit.Actor = requestAuthor;
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.SetProgress(50);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var entry = await read.ChangeLog.SingleAsync(e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.ActorGuid.ShouldBe(requestAuthor);
    }

    [Fact]
    public async Task SystemGeneratedProgress_IsLoggedSystemGenerated_AndEmitsNoEditNotice()
    {
        var (ctx, _) = CreateAuditingContext(Guid.NewGuid());
        await using (ctx)
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.SetProgress(60, isSystemGenerated: true);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var entry = await read.ChangeLog.SingleAsync(e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.Kind.ShouldBe(AssignmentChangeKind.ProgressChanged);
        entry.IsSystemGenerated.ShouldBeTrue();
        (await read.Set<OutboxMessage>().AnyAsync(m => m.Type == AssignmentEditedNotification.MessageType,
            TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task UserProgress_IsLoggedUserGenerated_AndEmitsEditNotice()
    {
        var (ctx, _) = CreateAuditingContext(Guid.NewGuid());
        await using (ctx)
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.SetProgress(60);
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var entry = await read.ChangeLog.SingleAsync(e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.Kind.ShouldBe(AssignmentChangeKind.ProgressChanged);
        entry.IsSystemGenerated.ShouldBeFalse();
        (await read.Set<OutboxMessage>().AnyAsync(m => m.Type == AssignmentEditedNotification.MessageType,
            TestContext.Current.CancellationToken))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task CoworkerAssignment_PersistsStableCoworkingFieldKey()
    {
        var coworker = Guid.NewGuid();
        await using (var seed = CreateContext())
        {
            seed.People.Add(new Person { GUID = coworker });
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var (ctx, _) = CreateAuditingContext(Guid.NewGuid());
        await using (ctx)
        {
            var a = await ctx.Assignments.SingleAsync(x => x.Id == _assignmentId, TestContext.Current.CancellationToken);
            a.AssignPerson(coworker, Relationship.Coworker, "Coworker Name");
            await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = CreateContext();
        var entry = await read.ChangeLog.SingleAsync(e => e.AssignmentId == _assignmentId, TestContext.Current.CancellationToken);
        entry.Kind.ShouldBe(AssignmentChangeKind.PersonAssigned);
        entry.Fields.ShouldContain(f => f.Field == "Coworking" && f.To == coworker.ToString());
    }
}
