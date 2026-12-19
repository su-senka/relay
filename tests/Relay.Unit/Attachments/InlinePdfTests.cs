using System.Text.Json;
using Shouldly;
using Relay.Api.Controllers;

namespace Relay.Unit.Attachments;

/// <summary>The attachment viewer frames a PDF from /files/attachments/{id}, not a blob (Chrome blocks its viewer there).</summary>
public sealed class InlinePdfTests
{
    [Theory]
    [InlineData("plan.pdf", true)]
    [InlineData("Plan.PDF", true)]
    [InlineData("page.html", false)]
    [InlineData("image.svg", false)]
    [InlineData("pdf", false)]
    [InlineData("report.pdf.html", false)]
    public void Only_a_pdf_is_ever_sent_inline(string fileName, bool expected)
        => AttachmentsV1Controller.IsInlinePdf(fileName).ShouldBe(expected);

    [Fact]
    public void The_bff_forwards_the_frame_url_to_the_inline_download()
    {
        var path = Path.Combine(RepoRoot(), "src", "Relay.Web", "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var route = doc.RootElement.GetProperty("ReverseProxy").GetProperty("Routes").GetProperty("attachment-pdf");

        route.GetProperty("Match").GetProperty("Path").GetString().ShouldBe("/files/attachments/{id:int}");
        route.GetProperty("Match").GetProperty("Methods").EnumerateArray().Select(m => m.GetString()).ShouldBe(["GET"]);
        route.GetProperty("AuthorizationPolicy").GetString().ShouldBe("ApiProxy");

        var transforms = route.GetProperty("Transforms").EnumerateArray()
            .Select(t => t.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()))
            .ToList();
        transforms.ShouldContain(t => t.GetValueOrDefault("PathPattern") == "/api/v1/attachments/{id}/download");
        transforms.ShouldContain(t => t.GetValueOrDefault("QueryValueParameter") == "inline" && t.GetValueOrDefault("Set") == "true");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Relay.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Relay.sln not found above the test output.");
    }
}
