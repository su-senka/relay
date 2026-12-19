using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Behaviors;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Features.Attachments.Commands.RestoreAttachment;
using Relay.Core.Features.Attachments.Exceptions;
using Relay.Core.Features.Attachments.Queries.GetAttachmentDownload;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>Restoring a deleted attachment: super-admin only, with a history row, and only when it can work.</summary>
public sealed class RestoreAttachmentTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private AdminAttachmentWorld _w = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        _w = new AdminAttachmentWorld(Fixture);
        await _w.SeedAsync(TestContext.Current.CancellationToken);
    }

    private static IFileStorageService Storage(bool fileExists = true)
    {
        var storage = Substitute.For<IFileStorageService>();
        if (fileExists)
        {
            storage.GetInfoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((777L, DateTime.UtcNow));
            storage.OpenReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));
        }
        else
        {
            storage.GetInfoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns<Task<(long, DateTime)>>(_ => throw new FileNotFoundException());
        }

        return storage;
    }

    private async Task Restore(int id, IFileStorageService storage)
    {
        var audit = new AuditContext();
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(_w.SuperAdmin);
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(Fixture.ConnectionString, o => o.UseHierarchyId())
            .AddInterceptors(new AuditSaveChangesInterceptor(currentUser, audit))
            .Options;
        await using var ctx = new RelayContext(options);
        var uow = AdminAttachmentWorld.Uow(ctx);

        await new RestoreAttachmentHandler(uow, storage, currentUser, audit)
            .Handle(new RestoreAttachmentCommand(id), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SuperAdmin_RestoresDeletedFile_HistoryRowWritten_AndItDownloadsAgain()
    {
        var storage = Storage();
        await Restore(_w.DeletedFile, storage);

        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();
        var row = await ctx.Attachments.SingleAsync(a => a.Id == _w.DeletedFile, ct);
        row.IsHidden.ShouldBeFalse();
        row.DateDeleted.ShouldBeNull();

        var entry = await ctx.Set<AssignmentChangeLogEntry>().SingleAsync(e => e.Kind == AssignmentChangeKind.AttachmentRestored, ct);
        entry.AssignmentId.ShouldBe(_w.PlainTask);
        entry.ActorGuid.ShouldBe(_w.SuperAdmin);

        var download = await new GetAttachmentDownloadHandler(AdminAttachmentWorld.Uow(ctx), storage)
            .Handle(new GetAttachmentDownloadQuery(_w.DeletedFile), ct);
        download.DownloadName.ShouldBe("a-deleted.docx");
    }

    [Fact]
    public async Task OnlySuperAdmins_PassTheAuthorizer()
    {
        var ct = TestContext.Current.CancellationToken;
        var departmentAdmin = new RestoreAttachmentAuthorizer(AdminAttachmentWorld.Principal(AdminAttachmentWorld.Caller(_w.AdminA)));
        var superAdmin = new RestoreAttachmentAuthorizer(AdminAttachmentWorld.Principal(AdminAttachmentWorld.Caller(_w.SuperAdmin, true)));

        (await departmentAdmin.AuthorizeAsync(new RestoreAttachmentCommand(1), ct)).IsAuthorized.ShouldBeFalse();
        (await superAdmin.AuthorizeAsync(new RestoreAttachmentCommand(1), ct)).IsAuthorized.ShouldBeTrue();
    }

    [Fact]
    public async Task AnActiveRow_IsRefused()
    {
        var ex = await Should.ThrowAsync<AttachmentRestoreConflictException>(() => Restore(_w.ActiveFile, Storage()));
        ex.Message.ShouldBe("The attachment isn't deleted.");
    }

    [Fact]
    public async Task ASameNamedActiveAttachment_BlocksIt()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var ctx = CreateContext())
        {
            // A new active upload took the name of the deleted one.
            (await ctx.Attachments.SingleAsync(a => a.Id == _w.ActiveFile, ct)).Name = "a-deleted.docx";
            await ctx.SaveChangesAsync(ct);
        }

        var ex = await Should.ThrowAsync<AttachmentRestoreConflictException>(() => Restore(_w.DeletedFile, Storage()));
        ex.Message.ShouldBe("The task already has an active attachment with the same name.");
    }

    [Fact]
    public async Task AMissingFile_BlocksIt()
    {
        var ex = await Should.ThrowAsync<AttachmentRestoreConflictException>(() => Restore(_w.DeletedFile, Storage(fileExists: false)));
        ex.Message.ShouldBe("The attachment's file is missing from storage.");
    }

    [Fact]
    public async Task ADeletedTask_BlocksIt()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var ctx = CreateContext())
        {
            (await ctx.Attachments.SingleAsync(a => a.Id == _w.DeletedTaskFile, ct)).IsHidden = true;
            await ctx.SaveChangesAsync(ct);
        }

        var ex = await Should.ThrowAsync<AttachmentRestoreConflictException>(() => Restore(_w.DeletedTaskFile, Storage()));
        ex.Message.ShouldBe("The attachment's task is deleted.");
    }

    [Fact]
    public async Task AMissingRow_IsNotFound()
        => await Should.ThrowAsync<KeyNotFoundException>(() => Restore(999_999, Storage()));
}
