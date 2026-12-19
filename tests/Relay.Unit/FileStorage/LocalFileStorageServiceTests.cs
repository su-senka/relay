using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Relay.Infra.FileStorage;
using Relay.Infra.FileStorage.Configuration;
using Shouldly;

namespace Relay.Unit.FileStorage;

public sealed class LocalFileStorageServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"pp-storage-tests-{Guid.NewGuid():N}");
    private readonly LocalFileStorageService _service;

    public LocalFileStorageServiceTests()
    {
        _service = new LocalFileStorageService(
            Options.Create(new FileStorageOptions { Root = _root }),
            NullLogger<LocalFileStorageService>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static MemoryStream Content(string text) => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task SaveAndGet_RoundTripsContent()
    {
        var identifier = await _service.SaveFileAsync("1000/26/002", "report.docx", Content("original"),
            cancellationToken: TestContext.Current.CancellationToken);

        identifier.ShouldBe("1000/26/002/report.docx");
        Encoding.UTF8.GetString(await _service.GetFileAsync(identifier, TestContext.Current.CancellationToken)).ShouldBe("original");
    }

    [Fact]
    public async Task ReplaceFile_OverwritesExistingContent()
    {
        var identifier = await _service.SaveFileAsync("folder", "file.xlsx", Content("v1"),
            cancellationToken: TestContext.Current.CancellationToken);

        await _service.ReplaceFileAsync(identifier, Content("v2 with more bytes"), TestContext.Current.CancellationToken);

        Encoding.UTF8.GetString(await _service.GetFileAsync(identifier,
            TestContext.Current.CancellationToken)).ShouldBe("v2 with more bytes");
    }

    [Fact]
    public async Task OpenRead_StreamsTheContent()
    {
        var identifier = await _service.SaveFileAsync("folder", "s.docx", Content("streamed"),
            cancellationToken: TestContext.Current.CancellationToken);

        await using var stream = await _service.OpenReadAsync(identifier, TestContext.Current.CancellationToken);
        using var reader = new StreamReader(stream);
        (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldBe("streamed");
    }

    [Fact]
    public async Task GetInfo_ChangesWhenTheFileIsReplaced_AndMissingFilesThrow()
    {
        var identifier = await _service.SaveFileAsync("folder", "i.docx", Content("v1"),
            cancellationToken: TestContext.Current.CancellationToken);
        var before = await _service.GetInfoAsync(identifier, TestContext.Current.CancellationToken);
        before.Length.ShouldBe(2);

        await _service.ReplaceFileAsync(identifier, Content("version two"), TestContext.Current.CancellationToken);
        var after = await _service.GetInfoAsync(identifier, TestContext.Current.CancellationToken);

        after.Length.ShouldBe(11);
        $"{after.Length}-{after.LastWriteUtc.Ticks}".ShouldNotBe($"{before.Length}-{before.LastWriteUtc.Ticks}");
        await Should.ThrowAsync<FileNotFoundException>(() => _service.GetInfoAsync("folder/none.docx", TestContext.Current.CancellationToken));
        await Should.ThrowAsync<FileNotFoundException>(() => _service.OpenReadAsync("folder/none.docx", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReplaceFile_MissingFile_Throws()
    {
        await Should.ThrowAsync<FileNotFoundException>(
            _service.ReplaceFileAsync("folder/missing.docx", Content("x"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetFile_MissingFile_Throws()
    {
        await Should.ThrowAsync<FileNotFoundException>(_service.GetFileAsync("nope/missing.docx", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DeleteFile_RemovesFile_AndIsIdempotent()
    {
        var identifier = await _service.SaveFileAsync("folder", "gone.docx", Content("x"),
            cancellationToken: TestContext.Current.CancellationToken);

        await _service.DeleteFileAsync(identifier, TestContext.Current.CancellationToken);
        await _service.DeleteFileAsync(identifier, TestContext.Current.CancellationToken);

        await Should.ThrowAsync<FileNotFoundException>(_service.GetFileAsync(identifier, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("folder/../../outside.txt")]
    public async Task GetFile_PathTraversalIdentifier_IsRejected(string identifier)
    {
        await Should.ThrowAsync<ArgumentException>(_service.GetFileAsync(identifier, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("sub/name.docx")]
    [InlineData("..\\name.docx")]
    public async Task SaveFile_FileNameWithSeparators_IsRejected(string fileName)
    {
        await Should.ThrowAsync<ArgumentException>(
            _service.SaveFileAsync("folder", fileName, Content("x"), cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveFile_ConcurrentReaderDuringReplace_SeesCompleteContent()
    {
        var identifier = await _service.SaveFileAsync("folder", "atomic.docx", Content(new string('a', 512_000)),
            cancellationToken: TestContext.Current.CancellationToken);

        var replace = _service.ReplaceFileAsync(identifier, Content(new string('b', 512_000)), TestContext.Current.CancellationToken);
        var read = _service.GetFileAsync(identifier, TestContext.Current.CancellationToken);
        await Task.WhenAll(replace, read);

        var bytes = await read;
        bytes.Length.ShouldBe(512_000);
        bytes.Distinct().Count().ShouldBe(1);
    }
}
