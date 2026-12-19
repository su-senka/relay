using Microsoft.AspNetCore.Http;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments.Commands.AddAttachment;
using Relay.Core.Features.Attachments.Contracts.Commands.AddAttachment;
using Relay.Core.Features.Auditing;
using Attachment = Relay.Core.Domain.Entities.Attachment;

namespace Relay.Unit.Attachments;

public sealed class AddAttachmentHandlerTests
{
    private static readonly DateTime Backdated = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static (AddAttachmentHandler Sut, IUnitOfWork Uow) Build(Attachment? existing)
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.GetAssignmentStorageKeyAsync(5, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        uow.AttachmentsRepository.GetByAssignmentAndNameAsync(5, "a.txt", Arg.Any<CancellationToken>()).Returns(existing);
        var storage = Substitute.For<IFileStorageService>();
        storage.SaveFileAsync(default!, default!, default!, default, default).ReturnsForAnyArgs("key");
        return (new AddAttachmentHandler(uow, storage, Substitute.For<IAuditContext>()), uow);
    }

    private static IFormFile File()
    {
        var f = Substitute.For<IFormFile>();
        f.FileName.Returns("a.txt");
        f.ContentType.Returns("text/plain");
        f.Length.Returns(1234L);
        f.OpenReadStream().Returns(_ => new MemoryStream([1]));
        return f;
    }

    private static AddAttachmentRequest Req() => new()
    {
        AssignmentId = 5, AuthorGuid = Guid.NewGuid().ToString(), DateInserted = Backdated, Overwrite = true
    };

    [Fact]
    public async Task A_new_file_gets_the_server_clock_not_the_client_date()
    {
        var (sut, uow) = Build(null);

        await sut.AddNewAttachmentAsync(File(), Req());

        await uow.AttachmentsRepository.Received(1).AddAsync(Arg.Is<Attachment>(a =>
            (DateTime.UtcNow - a.DateInserted).Duration() < TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public async Task An_overwrite_gets_the_server_clock_not_the_client_date()
    {
        var existing = new Attachment { Id = 9, Name = "a.txt", ContentType = "x", FilePath = "p", IsHidden = false, DateInserted = Backdated };
        var (sut, _) = Build(existing);

        await sut.AddNewAttachmentAsync(File(), Req());

        (DateTime.UtcNow - existing.DateInserted).Duration().ShouldBeLessThan(TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task A_new_file_stores_its_size()
    {
        var (sut, uow) = Build(null);

        await sut.AddNewAttachmentAsync(File(), Req());

        await uow.AttachmentsRepository.Received(1).AddAsync(Arg.Is<Attachment>(a => a.SizeBytes == 1234L));
    }

    [Fact]
    public async Task An_overwrite_updates_the_size_also_of_a_restored_deleted_row()
    {
        var existing = new Attachment { Id = 9, Name = "a.txt", ContentType = "x", FilePath = "p", IsHidden = true, SizeBytes = 7 };
        var (sut, _) = Build(existing);

        await sut.AddNewAttachmentAsync(File(), Req());

        existing.SizeBytes.ShouldBe(1234L);
    }
}
