using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Attachments.Queries.GetAttachmentDownload;

namespace Relay.Unit.Attachments;

public sealed class GetAttachmentDownloadHandlerTests
{
    private static (GetAttachmentDownloadHandler Sut, IFileStorageService Storage) Build(Attachment attachment)
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.AttachmentsRepository.GetByIdAsync(1).Returns(attachment);
        var storage = Substitute.For<IFileStorageService>();
        storage.OpenReadAsync("a/b.txt", Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));
        return (new GetAttachmentDownloadHandler(uow, storage), storage);
    }

    private static Attachment Make(bool hidden, DateTime? deleted = null)
        => new() { Id = 1, Name = "b.txt", ContentType = "text/plain", FilePath = "a/b.txt", IsHidden = hidden, DateDeleted = deleted };

    [Fact]
    public async Task A_hidden_attachment_is_not_found_and_its_file_is_never_read()
    {
        var (sut, storage) = Build(Make(hidden: true));

        await Should.ThrowAsync<KeyNotFoundException>(() => sut.Handle(new GetAttachmentDownloadQuery(1), CancellationToken.None));
        await storage.DidNotReceive().OpenReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_deleted_attachment_is_not_found()
    {
        var (sut, storage) = Build(Make(hidden: false, deleted: DateTime.UtcNow));

        await Should.ThrowAsync<KeyNotFoundException>(() => sut.Handle(new GetAttachmentDownloadQuery(1), CancellationToken.None));
        await storage.DidNotReceive().OpenReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_visible_attachment_returns_a_stream_of_its_bytes()
    {
        var (sut, _) = Build(Make(hidden: false));

        var result = await sut.Handle(new GetAttachmentDownloadQuery(1), CancellationToken.None);

        await using var content = result.Content;
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, TestContext.Current.CancellationToken);
        copy.ToArray().ShouldBe([1, 2, 3]);
    }
}
