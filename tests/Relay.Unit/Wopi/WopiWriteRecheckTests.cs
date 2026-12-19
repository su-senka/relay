using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Relay.Api.Controllers;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Domain.Entities;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Unit.Wopi;

/// <summary>
/// A WOPI token carries the write right as it was when the session opened. Someone removed from
/// the task since then must not be able to save from a Collabora session that is still open
///.
/// </summary>
public sealed class WopiWriteRecheckTests
{
    private const int AttachmentId = 3;
    private const int AssignmentId = 11;
    private static readonly Guid Caller = Guid.NewGuid();

    private readonly IAssignmentAuthorizationService _authz = Substitute.For<IAssignmentAuthorizationService>();
    private readonly IFileStorageService _storage = Substitute.For<IFileStorageService>();
    private readonly IWopiLockStore _locks = Substitute.For<IWopiLockStore>();
    private IUnitOfWork Uow { get; set; } = null!;

    private WopiController Build(bool tokenCanWrite, bool isSuperAdmin = false, bool canRead = true)
    {
        _authz.CanOpenAttachmentFilesAsync(AssignmentId, Arg.Any<ClaimsPrincipal>()).Returns(canRead);
        var tokens = Substitute.For<IWopiTokenService>();
        tokens.ValidateToken("t").Returns(new WopiTokenPayload
        {
            AttachmentId = AttachmentId,
            UserGuid = Caller,
            UserName = "Sam",
            CanWrite = tokenCanWrite,
            IsSuperAdmin = isSuperAdmin,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(30)
        });

        var uow = Substitute.For<IUnitOfWork>();
        uow.AttachmentsRepository.GetByIdAsync(AttachmentId).Returns(new Attachment
        {
            Id = AttachmentId, AssignmentId = AssignmentId, Name = "plan.docx",
            ContentType = "application/octet-stream", FilePath = "p"
        });
        _storage.OpenReadAsync("p", Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));
        _storage.GetInfoAsync("p", Arg.Any<CancellationToken>()).Returns((3L, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        Uow = uow;
        return new WopiController(uow, _storage, tokens, _locks, _authz,
            Options.Create(new WopiOptions()), NullLogger<WopiController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private void TaskRuleAllowsWrite(bool allowed)
        => _authz.CanWriteAttachmentsAsync(AssignmentId, Arg.Is<ClaimsPrincipal>(u => u.GetGuid() == Caller.ToString()))
            .Returns(allowed);

    [Fact]
    public async Task PutFile_Rejected_WhenWriteWasLostAfterTheSessionOpened()
    {
        TaskRuleAllowsWrite(false);
        var sut = Build(tokenCanWrite: true);

        var result = await sut.PutFile(AttachmentId, "t", CancellationToken.None);

        result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        await _storage.DidNotReceiveWithAnyArgs().ReplaceFileAsync(default!, default!, default);
    }

    [Fact]
    public async Task PutFile_Saves_WhenTheTaskStillGrantsWrite()
    {
        TaskRuleAllowsWrite(true);
        var sut = Build(tokenCanWrite: true);

        var result = await sut.PutFile(AttachmentId, "t", CancellationToken.None);

        result.ShouldBeOfType<OkResult>();
        await _storage.Received(1).ReplaceFileAsync("p", Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PutFile_RecordsTheStoredSize_Issue1()
    {
        TaskRuleAllowsWrite(true);
        var sut = Build(tokenCanWrite: true);
        _storage.GetInfoAsync("p", Arg.Any<CancellationToken>()).Returns((4096L, DateTime.UtcNow));

        await sut.PutFile(AttachmentId, "t", CancellationToken.None);

        await Uow.AttachmentsRepository.Received(1).UpdateAsync(Arg.Is<Attachment>(a => a.SizeBytes == 4096L));
    }

    [Fact]
    public async Task PutFile_ReadOnlyToken_IsNeverUpgraded()
    {
        TaskRuleAllowsWrite(true);
        var sut = Build(tokenCanWrite: false);

        var result = await sut.PutFile(AttachmentId, "t", CancellationToken.None);

        result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task CheckFileInfo_ReportsReadOnly_WhenWriteWasLost()
    {
        TaskRuleAllowsWrite(false);
        var sut = Build(tokenCanWrite: true);

        var result = await sut.CheckFileInfo(AttachmentId, "t", CancellationToken.None);

        var json = JsonSerializer.SerializeToElement(result.ShouldBeOfType<JsonResult>().Value);
        json.GetProperty("UserCanWrite").GetBoolean().ShouldBeFalse();
        json.GetProperty("ReadOnly").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Lock_Rejected_WhenWriteWasLost_ButUnlockStillWorks()
    {
        TaskRuleAllowsWrite(false);
        var sut = Build(tokenCanWrite: true);
        sut.Request.Headers["X-WOPI-Override"] = "LOCK";
        sut.Request.Headers["X-WOPI-Lock"] = "L";

        var lockResult = await sut.LockOperations(AttachmentId, "t", CancellationToken.None);
        lockResult.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);

        sut.Request.Headers["X-WOPI-Override"] = "UNLOCK";
        _locks.TryUnlockAsync(AttachmentId, "L", Arg.Any<CancellationToken>()).Returns(true);
        (await sut.LockOperations(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<OkResult>();
    }

    [Fact]
    public async Task SuperAdminFlag_IsPassedToTheRuleAsTheRole()
    {
        _authz.CanWriteAttachmentsAsync(AssignmentId, Arg.Is<ClaimsPrincipal>(u => u.IsSuperAdmin())).Returns(true);
        var sut = Build(tokenCanWrite: true, isSuperAdmin: true);

        (await sut.PutFile(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<OkResult>();
    }

    [Fact]
    public async Task CheckFileInfo_And_GetFile_Give404_WhenReadWasLost()
    {
        var sut = Build(tokenCanWrite: true, canRead: false);

        (await sut.CheckFileInfo(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<NotFoundResult>();
        (await sut.GetFile(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<NotFoundResult>();
        await _storage.DidNotReceiveWithAnyArgs().OpenReadAsync(default!, default);
        await _storage.DidNotReceiveWithAnyArgs().GetInfoAsync(default!, default);
    }

    [Fact]
    public async Task CheckFileInfo_And_GetFile_Work_WhenReadIsStillGranted()
    {
        TaskRuleAllowsWrite(false);
        var sut = Build(tokenCanWrite: false, canRead: true);

        (await sut.CheckFileInfo(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<JsonResult>();
        (await sut.GetFile(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<FileStreamResult>();
    }

    [Fact]
    public async Task AdminOfASharedDepartment_ViewsTheFile_ButCannotSave_Issue1()
    {
        // Reads through the file-open rule only (CanReadAttachmentsAsync stays false), no write right.
        _authz.CanReadAttachmentsAsync(AssignmentId, Arg.Any<ClaimsPrincipal>()).Returns(false);
        TaskRuleAllowsWrite(false);
        var sut = Build(tokenCanWrite: false, canRead: true);

        (await sut.CheckFileInfo(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<JsonResult>();
        (await sut.GetFile(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<FileStreamResult>();
        (await sut.PutFile(AttachmentId, "t", CancellationToken.None)).ShouldBeOfType<StatusCodeResult>()
            .StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        await _storage.DidNotReceiveWithAnyArgs().ReplaceFileAsync(default!, default!, default);
    }

    [Fact]
    public async Task CheckFileInfo_TakesSizeAndVersionFromTheStorageInfo_WithoutReadingTheFile()
    {
        var sut = Build(tokenCanWrite: false);
        var first = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _storage.GetInfoAsync("p", Arg.Any<CancellationToken>()).Returns((3L, first), (5L, first.AddSeconds(30)));

        string Version(IActionResult r) => JsonSerializer.SerializeToElement(r.ShouldBeOfType<JsonResult>().Value).GetProperty("Version").GetString()!;

        var before = Version(await sut.CheckFileInfo(AttachmentId, "t", CancellationToken.None));
        var afterPut = Version(await sut.CheckFileInfo(AttachmentId, "t", CancellationToken.None));

        before.ShouldBe($"3-{first.Ticks}");
        afterPut.ShouldNotBe(before);
        await _storage.DidNotReceiveWithAnyArgs().GetFileAsync(default!, default);
        await _storage.DidNotReceiveWithAnyArgs().OpenReadAsync(default!, default);
    }
}
