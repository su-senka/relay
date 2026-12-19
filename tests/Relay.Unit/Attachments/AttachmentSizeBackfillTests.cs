using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments;

namespace Relay.Unit.Attachments;

/// <summary>The nightly job fills in sizes of rows from before issue #1.</summary>
public sealed class AttachmentSizeBackfillTests
{
    private sealed class Rows(params (int Id, string Path)[] all)
    {
        public readonly Dictionary<int, long> Saved = new();
        public int Batches;

        public IReadOnlyList<(int Id, string FilePath)> Next(int afterId, int take)
        {
            Batches++;
            return all.Where(r => r.Id > afterId && !Saved.ContainsKey(r.Id)).OrderBy(r => r.Id)
                .Take(take).Select(r => (r.Id, r.Path)).ToList();
        }
    }

    private static (AttachmentStorageAuditJob Sut, IFileStorageService Storage, Rows Rows) Build(params (int, string)[] rows)
    {
        var data = new Rows(rows);
        var uow = Substitute.For<IUnitOfWork>();
        uow.AttachmentsRepository.GetRowsWithoutSizeAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(c => Task.FromResult(data.Next(c.ArgAt<int>(0), c.ArgAt<int>(1))));
        uow.AttachmentsRepository.SetSizesAsync(Arg.Any<IReadOnlyDictionary<int, long>>(), Arg.Any<CancellationToken>())
            .Returns(c =>
            {
                foreach (var (k, v) in c.Arg<IReadOnlyDictionary<int, long>>())
                    data.Saved[k] = v;
                return Task.CompletedTask;
            });
        var storage = Substitute.For<IFileStorageService>();
        return (new AttachmentStorageAuditJob(Substitute.For<IMediator>(), uow, storage,
            NullLogger<AttachmentStorageAuditJob>.Instance), storage, data);
    }

    [Fact]
    public async Task Sizes_are_filled_and_missing_files_skipped_without_looping_forever()
    {
        var (sut, storage, data) = Build((1, "a"), (2, "gone"), (3, "c"));
        storage.GetInfoAsync("a", Arg.Any<CancellationToken>()).Returns((10L, DateTime.UtcNow));
        storage.GetInfoAsync("c", Arg.Any<CancellationToken>()).Returns((30L, DateTime.UtcNow));
        storage.GetInfoAsync("gone", Arg.Any<CancellationToken>()).Returns<Task<(long, DateTime)>>(_ => throw new FileNotFoundException());

        await sut.BackfillSizesAsync(CancellationToken.None);

        data.Saved.ShouldBe(new Dictionary<int, long> { [1] = 10, [3] = 30 });
        data.Batches.ShouldBe(2, "one batch with all three rows, then the empty one");
    }

    [Fact]
    public async Task More_rows_than_one_batch_are_all_processed()
    {
        var (sut, storage, data) = Build(Enumerable.Range(1, 1200).Select(i => (i, $"f{i}")).ToArray());
        storage.GetInfoAsync(default!, default).ReturnsForAnyArgs((5L, DateTime.UtcNow));

        await sut.BackfillSizesAsync(CancellationToken.None);

        data.Saved.Count.ShouldBe(1200);
    }
}
