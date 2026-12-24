using System.Xml.Linq;
using Shouldly;

namespace Relay.Unit.Web;

/// <summary>
/// What `dotnet publish` puts into Relay.Web's wwwroot. Static files are served before sign-in, so anything copied
/// there is public.
/// </summary>
public sealed class PublishedClientTests
{
    [Fact]
    public void The_published_client_leaves_out_the_source_maps()
    {
        var csproj = XDocument.Load(Path.Combine(RepoRoot(), "src", "Relay.Web", "Relay.Web.csproj"));

        var dist = csproj.Descendants("DistFiles").ShouldHaveSingleItem();

        dist.Attribute("Include")!.Value.ShouldBe(@"$(SpaRoot)dist\**");
        var exclude = dist.Attribute("Exclude");
        exclude.ShouldNotBeNull();
        exclude.Value.ShouldContain("*.map");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Relay.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Relay.sln not found above the test output.");
    }
}
