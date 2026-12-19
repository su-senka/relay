using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;
using Shouldly;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Domain;

/// <summary>
/// The glossary: task · sub-task · parent task, the states
/// exactly as decided, and no "Closed" state. The scan reads every C# source and e-mail template the
/// server ships, comments included (the web has its own scan in lib/glossary.test.ts).
/// </summary>
public sealed partial class GlossaryTests
{
    [GeneratedRegex(@"\bsubordinate\b|\bsuperior task|""Closed""", RegexOptions.IgnoreCase)]
    private static partial Regex Banned();

    [Fact]
    public void No_server_source_uses_the_banned_words()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var files = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".sbn", StringComparison.Ordinal))
            .Where(f => !Skipped(Path.GetRelativePath(src, f)))
            .ToList();
        files.Count.ShouldBeGreaterThan(100);

        var hits = files
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, line)))
            .Where(x => Banned().IsMatch(x.line))
            .Select(x => $"{Path.GetRelativePath(src, x.f)}:{x.i + 1}: {x.line.Trim()}")
            .ToList();

        hits.ShouldBeEmpty();
    }

    [Fact]
    public void States_are_named_as_decided()
    {
        new[] { AssignmentState.Ongoing, AssignmentState.InReview, AssignmentState.Completed, AssignmentState.Canceled }
            .Select(Display).ShouldBe(["Ongoing", "In review", "Completed", "Canceled"]);
        EmailChangeLabels.Value(AuditFieldKeys.State, "Completed", null).ShouldBe("Completed");
    }

    // What the build or the web's npm writes is not ours; migrations are a record of the past.
    private static bool Skipped(string relative) =>
        relative.Split(Path.DirectorySeparatorChar) is var parts
        && parts.Any(p => p is "bin" or "obj" or "node_modules" or "Migrations");

    private static string Display(AssignmentState state) =>
        typeof(AssignmentState).GetField(state.ToString())!.GetCustomAttribute<DisplayAttribute>()!.Name!;

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Relay.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Relay.sln not found above the test output.");
    }
}
