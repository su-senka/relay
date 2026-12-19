using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Auditing;

/// <summary>
/// Attachment entries name the files, so the history leaves them out for someone who may read the
/// assignment but not its attachments - before paging, so a page still holds `take` entries.
/// </summary>
public sealed class HistoryAttachmentFilterTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly AssignmentChangeKind[] AttachmentKinds =
        [AssignmentChangeKind.AttachmentAdded, AssignmentChangeKind.AttachmentRemoved];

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

    private async Task RaiseAsync(params IDomainEvent[] events)
    {
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(Guid.NewGuid());
        var audit = new AuditContext { Actor = Guid.NewGuid() };
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(new AuditSaveChangesInterceptor(currentUser, audit))
            .Options;

        await using var ctx = new RelayContext(options);
        foreach (var e in events)
            audit.Raise(e);
        await ctx.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExcludedKinds_AreLeftOut_BeforePaging()
    {
        await RaiseAsync(new AssignmentRenamed(_assignmentId, "Name", "New name"));
        await RaiseAsync(new AttachmentAdded(_assignmentId, "secret.pdf"));
        await RaiseAsync(new AttachmentRemoved(_assignmentId, "secret.pdf"));

        await using var ctx = CreateContext();
        var service = new AssignmentHistoryService(ctx);
        var ct = TestContext.Current.CancellationToken;

        var everything = await service.GetChangeLogAsync(_assignmentId, maxCorrelations: 1, cancellationToken: ct);
        everything.ShouldAllBe(e => e.Kind == AssignmentChangeKind.AttachmentRemoved);

        // The newest entry without attachments is the rename, even though two attachment entries
        // are newer: a page of one is still one entry, not zero.
        var filtered = await service.GetChangeLogAsync(
            _assignmentId, maxCorrelations: 1, excludeKinds: AttachmentKinds, cancellationToken: ct);
        filtered.ShouldNotBeEmpty();
        filtered.ShouldAllBe(e => e.Kind == AssignmentChangeKind.Renamed);
    }

    [Fact]
    public async Task ExcludedKinds_AreLeftOut_OfAMixedChange()
    {
        await RaiseAsync(
            new AssignmentRenamed(_assignmentId, "Name", "New name"),
            new AttachmentAdded(_assignmentId, "secret.pdf"));

        await using var ctx = CreateContext();
        var filtered = await new AssignmentHistoryService(ctx).GetChangeLogAsync(
            _assignmentId, excludeKinds: AttachmentKinds, cancellationToken: TestContext.Current.CancellationToken);

        filtered.ShouldNotContain(e => AttachmentKinds.Contains(e.Kind));
        filtered.ShouldContain(e => e.Kind == AssignmentChangeKind.Renamed);
    }
}
