using System.Security.Claims;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;
using Relay.Api.Controllers;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentEditSession;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Attachments.Queries.GetAttachmentDownload;
using Relay.Core.Features.Attachments.Queries.GetAttachmentEditSession;
using Attachment = Relay.Core.Domain.Entities.Attachment;

namespace Relay.Unit.Attachments;

/// <summary>
/// An admin of a department a task is shared with opens its files only: download and the
/// edit session use the file-open rule, delete keeps the write rule, the list keeps the read rule.
/// </summary>
public sealed class AttachmentFileOpenRoutingTests
{
    private const int Id = 4, AssignmentId = 9;
    private static readonly Guid Caller = Guid.NewGuid();

    private readonly IAssignmentAuthorizationService _authz = Substitute.For<IAssignmentAuthorizationService>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    private AttachmentsV1Controller Build()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.AttachmentsRepository.GetByIdAsync(Id).Returns(new Attachment
        {
            Id = Id, AssignmentId = AssignmentId, Name = "a.txt", ContentType = "text/plain", FilePath = "p"
        });
        _mediator.Send(Arg.Any<GetAttachmentDownloadQuery>(), Arg.Any<CancellationToken>())
            .Returns(new AttachmentDownload { Content = new MemoryStream([1]), ContentType = "text/plain", DownloadName = "a.txt" });
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, Caller.ToString())], "test"));
        return new AttachmentsV1Controller(_mediator, uow, _authz)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
        };
    }

    private void SharedAdminOnly()
    {
        _authz.CanOpenAttachmentFilesAsync(AssignmentId, Arg.Any<ClaimsPrincipal>()).Returns(true);
        _authz.CanReadAttachmentsAsync(AssignmentId, Arg.Any<ClaimsPrincipal>()).Returns(false);
        _authz.CanWriteAttachmentsAsync(AssignmentId, Arg.Any<ClaimsPrincipal>()).Returns(false);
    }

    [Fact]
    public async Task Download_UsesTheFileOpenRule()
    {
        SharedAdminOnly();

        (await Build().DownloadAttachment(Id, CancellationToken.None)).ShouldBeOfType<FileStreamResult>();
    }

    [Fact]
    public async Task Download_IsForbidden_WhenNeitherRuleHolds()
    {
        (await Build().DownloadAttachment(Id, CancellationToken.None)).ShouldBeOfType<ForbidResult>();
    }

    [Fact]
    public async Task EditSession_ForTheSharedAdmin_IsReadOnly()
    {
        SharedAdminOnly();
        _mediator.Send(Arg.Any<GetAttachmentEditSessionQuery>(), Arg.Any<CancellationToken>())
            .Returns(new GetAttachmentEditSessionResponse { FileName = "a.txt" });

        await Build().GetAttachmentEditSession(Id, null, CancellationToken.None);

        await _mediator.Received(1).Send(Arg.Is<GetAttachmentEditSessionQuery>(q => !q.CanWrite), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_StaysWithTheWriteRule()
    {
        SharedAdminOnly();

        var result = await Build().DeleteAttachment(Id, null, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task TheAttachmentListStaysWithTheReadRule()
    {
        SharedAdminOnly();

        (await Build().GetAttachmentsByAssignment(AssignmentId, CancellationToken.None)).Result.ShouldBeOfType<ForbidResult>();
    }
}
