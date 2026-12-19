using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Attachments;
using Relay.Core.Features.Attachments.Exceptions;
using Relay.Core.Features.Attachments.Queries.GetAttachmentEditSession;
using Relay.Core.Features.Attachments.Queries.GetAttachmentsByAssignment;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Relay.Infra.Wopi;

namespace Relay.Unit.Wopi;

/// <summary>The eye: a read-only view of an attachment.</summary>
public sealed class AttachmentViewTests
{
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IWopiEditorUrlResolver _resolver = Substitute.For<IWopiEditorUrlResolver>();
    private readonly IWopiTokenService _tokens = Substitute.For<IWopiTokenService>();

    private static Attachment File(int id, string name) => new()
    {
        Id = id, AssignmentId = 11, Name = name, ContentType = "application/octet-stream", FilePath = "p"
    };

    // ---- Session ----

    private GetAttachmentEditSessionHandler SessionHandler(string fileName)
    {
        _uow.AttachmentsRepository.GetByIdAsync(3).Returns(File(3, fileName));
        _tokens.IssueToken(Arg.Any<WopiTokenPayload>()).Returns("token");
        return new GetAttachmentEditSessionHandler(_uow, _tokens, _resolver,
            Options.Create(new WopiOptions { HostBaseUrl = "https://tt", TokenSecret = new string('x', 40) }));
    }

    private static GetAttachmentEditSessionQuery Query(bool readOnly, bool canWrite = true)
        => new(3, Guid.NewGuid(), "Sam", canWrite, ReadOnly: readOnly);

    [Theory]
    [InlineData("plan.pdf")]
    [InlineData("foto.JPG")]
    [InlineData("notes.txt")]
    public async Task ReadOnly_NativeType_IssuesNoToken(string fileName)
    {
        var response = await SessionHandler(fileName).Handle(Query(readOnly: true), CancellationToken.None);

        response.Kind.ShouldBe(AttachmentViewPolicy.Native);
        response.FileName.ShouldBe(fileName);
        response.AccessToken.ShouldBeNull();
        _tokens.DidNotReceiveWithAnyArgs().IssueToken(default!);
    }

    [Fact]
    public async Task ReadOnly_OfficeFile_UsesTheViewAction_AndNeverWrites()
    {
        _resolver.GetViewUrlAsync(".docx", Arg.Any<CancellationToken>()).Returns("https://cool/view?");

        var response = await SessionHandler("plan.docx").Handle(Query(readOnly: true, canWrite: true), CancellationToken.None);

        response.Kind.ShouldBe(AttachmentViewPolicy.Collabora);
        response.ActionUrl!.ShouldStartWith("https://cool/view?WOPISrc=");
        _tokens.Received(1).IssueToken(Arg.Is<WopiTokenPayload>(p => !p.CanWrite));
    }

    [Fact]
    public async Task ReadOnly_TypeCollaboraCannotOpen_IsUnsupported()
    {
        _resolver.GetViewUrlAsync(".zip", Arg.Any<CancellationToken>()).Returns((string?)null);

        await Should.ThrowAsync<UnsupportedAttachmentInlineEditException>(
            () => SessionHandler("archiv.zip").Handle(Query(readOnly: true), CancellationToken.None));
    }

    [Fact]
    public async Task Edit_KeepsTheEditActionAndTheWriteRight()
    {
        _resolver.GetEditUrlAsync(".xlsx", Arg.Any<CancellationToken>()).Returns("https://cool/edit?");

        var response = await SessionHandler("budget.xlsx").Handle(Query(readOnly: false, canWrite: true), CancellationToken.None);

        response.ActionUrl!.ShouldStartWith("https://cool/edit?");
        _tokens.Received(1).IssueToken(Arg.Is<WopiTokenPayload>(p => p.CanWrite));
    }

    // ---- List: which rows get the eye ----

    private GetAttachmentsByAssignmentHandler ListHandler(params Attachment[] files)
    {
        _uow.AttachmentsRepository.GetAttachmentsByAssignmentAsync(11).Returns(files);
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson());
        var mapper = Substitute.For<IPersonsMapper>();
        mapper.ToPersonDto(Arg.Any<DirectoryPerson>()).Returns(new PersonDto());
        return new GetAttachmentsByAssignmentHandler(_uow, directory, mapper, _resolver,
            NullLogger<GetAttachmentsByAssignmentHandler>.Instance);
    }

    [Fact]
    public async Task List_MarksNativeCollaboraAndDownloadOnly()
    {
        _resolver.GetViewUrlAsync(".odt", Arg.Any<CancellationToken>()).Returns("https://cool/view?");
        _resolver.GetViewUrlAsync(".zip", Arg.Any<CancellationToken>()).Returns((string?)null);

        var rows = await ListHandler(File(1, "a.pdf"), File(2, "b.odt"), File(3, "c.zip"))
            .Handle(new GetAttachmentsByAssignmentQuery(11), CancellationToken.None);

        rows.Select(r => r.ViewMode).ShouldBe([AttachmentViewPolicy.Native, AttachmentViewPolicy.Collabora, null]);
    }

    [Fact]
    public async Task List_StillLoads_WhenCollaboraIsDown_AndOfficeKeepsItsEye()
    {
        _resolver.GetViewUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("down"));

        var rows = await ListHandler(File(1, "a.docx"), File(2, "b.odt"))
            .Handle(new GetAttachmentsByAssignmentQuery(11), CancellationToken.None);

        rows.Select(r => r.ViewMode).ShouldBe([AttachmentViewPolicy.Collabora, null]);
    }

    // ---- Discovery ----

    private const string Discovery = """
        <wopi-discovery><net-zone name="external-http">
          <app name="writer">
            <action name="edit" ext="docx" urlsrc="https://cool/edit?&lt;ui=UI_LLCC&amp;&gt;"/>
            <action name="view" ext="docx" urlsrc="https://cool/view?"/>
          </app>
          <app name="calc"><action name="edit" ext="xlsx" urlsrc="https://cool/calc?"/></app>
          <app name="draw"><action name="view" ext="vsdx" urlsrc="https://cool/draw?"/></app>
        </net-zone></wopi-discovery>
        """;

    private sealed class StaticHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/xml") });
    }

    private static CollaboraDiscoveryService DiscoveryService() => new(
        new HttpClient(new StaticHandler(Discovery)),
        Options.Create(new WopiOptions { CollaboraBaseUrl = "https://cool" }),
        new MemoryCache(new MemoryCacheOptions()),
        NullLogger<CollaboraDiscoveryService>.Instance);

    [Fact]
    public async Task Discovery_ViewPrefersTheViewAction_ThenFallsBackToEdit()
    {
        var sut = DiscoveryService();

        (await sut.GetViewUrlAsync(".docx")).ShouldBe("https://cool/view?");
        (await sut.GetViewUrlAsync(".xlsx")).ShouldBe("https://cool/calc?");
        (await sut.GetViewUrlAsync(".vsdx")).ShouldBe("https://cool/draw?");
        (await sut.GetViewUrlAsync(".zip")).ShouldBeNull();
    }

    [Fact]
    public async Task Discovery_EditIgnoresViewOnlyTypes()
    {
        var sut = DiscoveryService();

        (await sut.GetEditUrlAsync(".docx")).ShouldBe("https://cool/edit?");
        (await sut.GetEditUrlAsync(".vsdx")).ShouldBeNull();
    }
}
