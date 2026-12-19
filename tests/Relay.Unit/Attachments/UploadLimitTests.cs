using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Relay.Api.Controllers;
using Relay.Core.Features.Attachments;

namespace Relay.Unit.Attachments;

/// <summary>the advertised 50 MB must pass Kestrel (API) and the BFF route.</summary>
public sealed class UploadLimitTests
{
    [Fact]
    public void The_upload_request_limit_exceeds_the_file_limit()
        => AttachmentUploadOptions.MaxUploadRequestBytes.ShouldBeGreaterThan(AttachmentUploadOptions.DefaultAttachmentMaxSizeBytes);

    [Fact]
    public void UploadAttachment_raises_the_request_and_form_limits()
    {
        var method = typeof(AttachmentsV1Controller).GetMethod(nameof(AttachmentsV1Controller.UploadAttachment))!;

        var size = method.CustomAttributes
            .Where(a => a.AttributeType == typeof(RequestSizeLimitAttribute)).ShouldHaveSingleItem();
        size.ConstructorArguments.ShouldHaveSingleItem().Value.ShouldBe(AttachmentUploadOptions.MaxUploadRequestBytes);

        var form = method.GetCustomAttributes(typeof(RequestFormLimitsAttribute), false)
            .Cast<RequestFormLimitsAttribute>().ShouldHaveSingleItem();
        form.MultipartBodyLengthLimit.ShouldBe(AttachmentUploadOptions.MaxUploadRequestBytes);
    }

    [Fact]
    public void The_bff_has_an_upload_route_with_a_large_enough_body_limit()
    {
        var path = Path.Combine(RepoRoot(), "src", "Relay.Web", "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var routes = doc.RootElement.GetProperty("ReverseProxy").GetProperty("Routes");

        var upload = routes.EnumerateObject()
            .Select(r => r.Value)
            .Where(r => r.GetProperty("Match").TryGetProperty("Path", out var p) && p.GetString() == "/api/v1/attachments")
            .ShouldHaveSingleItem();

        upload.GetProperty("Match").GetProperty("Methods").EnumerateArray().Select(m => m.GetString()).ShouldBe(["POST"]);
        upload.GetProperty("MaxRequestBodySize").GetInt64().ShouldBeGreaterThanOrEqualTo(AttachmentUploadOptions.MaxUploadRequestBytes);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Relay.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Relay.sln not found above the test output.");
    }
}
