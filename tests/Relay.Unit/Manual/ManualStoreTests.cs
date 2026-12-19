using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using Relay.Api.Controllers;
using Relay.Core.Contracts.Manual;
using Relay.Infra.FileStorage;
using Relay.Infra.FileStorage.Configuration;
using Relay.Infra.Manual;

namespace Relay.Unit.Manual;

/// <summary>Admin → Manual: one PDF on the attachments volume, replaced on upload.</summary>
public sealed class ManualStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"tt-manual-tests-{Guid.NewGuid():N}");
    private readonly ManualStore _store;

    public ManualStoreTests()
    {
        _store = new ManualStore(Path.Combine(_root, ManualStore.FileName), NullLogger<ManualStore>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static MemoryStream Pdf(string body) => new(Encoding.ASCII.GetBytes($"%PDF-1.7\n{body}"));

    private static string ReadAll(Stream stream)
    {
        using (stream)
        using (var reader = new StreamReader(stream))
            return reader.ReadToEnd();
    }

    [Fact]
    public void No_manual_means_no_info_and_no_stream()
    {
        _store.GetInfo().ShouldBeNull();
        _store.OpenRead().ShouldBeNull();
    }

    [Fact]
    public async Task Save_creates_the_folder_and_the_file()
    {
        await _store.SaveAsync(Pdf("first"));

        var info = _store.GetInfo().ShouldNotBeNull();
        info.Length.ShouldBe(Pdf("first").Length);
        ReadAll(_store.OpenRead()!).ShouldEndWith("first");
    }

    [Fact]
    public async Task A_new_upload_replaces_the_old_one_and_leaves_no_temp_file()
    {
        await _store.SaveAsync(Pdf("first"));
        await _store.SaveAsync(Pdf("second"));

        ReadAll(_store.OpenRead()!).ShouldEndWith("second");
        Directory.GetFiles(_root).Select(Path.GetFileName).ShouldBe([ManualStore.FileName]);
    }

    [Fact]
    public async Task A_reader_keeps_its_copy_while_the_manual_is_replaced()
    {
        await _store.SaveAsync(Pdf("first"));
        var open = _store.OpenRead()!;

        await _store.SaveAsync(Pdf("second"));

        ReadAll(open).ShouldEndWith("first");
    }

    [Fact]
    public async Task Delete_removes_it_and_is_a_no_op_after()
    {
        await _store.SaveAsync(Pdf("first"));

        _store.Delete();
        _store.Delete();

        _store.GetInfo().ShouldBeNull();
    }

    [Theory]
    [InlineData("%PDF-1.4", true)]
    [InlineData("﻿%PDF-1.7", true)]
    [InlineData("PK\u0003\u0004", false)]
    [InlineData("<html>", false)]
    [InlineData("", false)]
    public void LooksLikePdf_reads_the_header(string head, bool expected)
        => IManualStore.LooksLikePdf(Encoding.UTF8.GetBytes(head)).ShouldBe(expected);

    [Fact]
    public async Task The_attachment_audit_does_not_count_the_manual_as_an_orphan()
    {
        await _store.SaveAsync(Pdf("first"));
        var attachments = new LocalFileStorageService(
            Options.Create(new FileStorageOptions { Root = _root }),
            NullLogger<LocalFileStorageService>.Instance);
        await attachments.SaveFileAsync("2026/1", "a.txt", new MemoryStream([1]));

        (await attachments.ListAllFilesAsync()).ShouldBe(["2026/1/a.txt"]);
    }

    [Fact]
    public void Upload_raises_the_request_and_form_limits_above_the_file_limit()
    {
        var method = typeof(ManualV1Controller).GetMethod(nameof(ManualV1Controller.Upload))!;

        ManualV1Controller.MaxUploadRequestBytes.ShouldBeGreaterThan(IManualStore.MaxBytes);
        method.CustomAttributes.Where(a => a.AttributeType == typeof(RequestSizeLimitAttribute)).ShouldHaveSingleItem()
            .ConstructorArguments.ShouldHaveSingleItem().Value.ShouldBe(ManualV1Controller.MaxUploadRequestBytes);
        method.GetCustomAttributes(typeof(RequestFormLimitsAttribute), false).Cast<RequestFormLimitsAttribute>()
            .ShouldHaveSingleItem().MultipartBodyLengthLimit.ShouldBe(ManualV1Controller.MaxUploadRequestBytes);
    }

    [Fact]
    public void The_bff_has_an_upload_route_with_a_large_enough_body_limit()
    {
        var path = Path.Combine(RepoRoot(), "src", "Relay.Web", "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var upload = doc.RootElement.GetProperty("ReverseProxy").GetProperty("Routes").EnumerateObject()
            .Select(r => r.Value)
            .Where(r => r.GetProperty("Match").TryGetProperty("Path", out var p) && p.GetString() == "/api/v1/manual")
            .ShouldHaveSingleItem();

        upload.GetProperty("Match").GetProperty("Methods").EnumerateArray().Select(m => m.GetString()).ShouldBe(["POST"]);
        upload.GetProperty("MaxRequestBodySize").GetInt64().ShouldBeGreaterThanOrEqualTo(ManualV1Controller.MaxUploadRequestBytes);
    }

    [Fact]
    public void The_bff_serves_the_pdf_outside_api_so_a_frame_can_load_it()
    {
        // A blob: frame inherits the app's CSP (object-src 'none'), which stops Chrome's PDF viewer.
        var path = Path.Combine(RepoRoot(), "src", "Relay.Web", "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var route = doc.RootElement.GetProperty("ReverseProxy").GetProperty("Routes").GetProperty("manual-pdf");

        route.GetProperty("Match").GetProperty("Path").GetString().ShouldBe("/manual.pdf");
        route.GetProperty("Match").GetProperty("Methods").EnumerateArray().Select(m => m.GetString()).ShouldBe(["GET"]);
        route.GetProperty("AuthorizationPolicy").GetString().ShouldBe("ApiProxy");
        route.GetProperty("Transforms").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("PathSet").GetString().ShouldBe("/api/v1/manual");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Relay.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Relay.sln not found above the test output.");
    }
}
