using System.Text.RegularExpressions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The documentation stays navigable: every relative Markdown link and every
/// <c>docs/…md</c> path a source file cites points at a file that exists, and the ADR index
/// lists every decision with a known status. Runs on docs-only PRs too (ci.yml).
/// </summary>
public sealed partial class DocsTests
{
    private static readonly string Root = RepoRoot();

    private static readonly string[] SkippedDirectories =
        [".git", "node_modules", ".venv", "bin", "obj", "dist", "test-results", "playwright-report"];

    [Fact]
    public void RelativeMarkdownLinks_PointAtExistingFiles()
    {
        var broken = (
            from file in Files("*.md")
            from Match link in MarkdownLink().Matches(File.ReadAllText(file))
            let target = link.Groups["target"].Value
            where !IsExternal(target)
            where !Exists(Path.GetDirectoryName(file)!, target)
            select $"{Relative(file)} -> {target}").ToList();

        Assert.Empty(broken);
    }

    [Fact]
    public void DocsPathsInSourceFiles_PointAtExistingFiles()
    {
        string[] patterns = ["*.cs", "*.razor", "*.py", "*.ts", "*.js", "*.css", "*.sh", "*.json"];
        var broken = (
            from pattern in patterns
            from file in Files(pattern)
            from Match path in DocsPath().Matches(File.ReadAllText(file))
            where !File.Exists(Path.Combine(Root, path.Value))
            select $"{Relative(file)} -> {path.Value}").Distinct().ToList();

        Assert.Empty(broken);
    }

    [Fact]
    public void AdrIndex_ListsEveryDecisionWithAKnownStatus()
    {
        var folder = Path.Combine(Root, "docs", "adr");
        var index = File.ReadAllText(Path.Combine(folder, "README.md"));
        var problems = new List<string>();
        foreach (var file in Directory.GetFiles(folder, "0*.md"))
        {
            var name = Path.GetFileName(file);
            if (!index.Contains($"]({name})", StringComparison.Ordinal))
            {
                problems.Add($"{name} is missing from docs/adr/README.md");
            }

            var status = File.ReadLines(file).FirstOrDefault(l => l.StartsWith("- Status:", StringComparison.Ordinal));
            if (status is null || !AdrStatus().IsMatch(status))
            {
                problems.Add($"{name}: status must start with proposed, accepted or superseded ({status ?? "none"})");
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void ConfigurationReference_NamesEveryKeyTheCodeReads()
    {
        var reference = File.ReadAllText(Path.Combine(Root, "docs", "configuration.md"));
        var app = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !Relative(f).Split(Path.DirectorySeparatorChar).Any(SkippedDirectories.Contains));
        var ingest = Directory.EnumerateFiles(Path.Combine(Root, "ingest", "daolicious_ingest"), "*.py");
        var missing = (
            from file in app.Concat(ingest)
            let text = File.ReadAllText(file)
            from Match key in ConfigKey().Matches(text).Concat(EnvironmentVariable().Matches(text))
            where !reference.Contains($"`{key.Value}", StringComparison.Ordinal)
            select $"{Relative(file)}: {key.Value}").Distinct().ToList();

        Assert.Empty(missing);
    }

    private static IEnumerable<string> Files(string pattern) =>
        Directory.EnumerateFiles(Root, pattern, SearchOption.AllDirectories)
            .Where(f => !Relative(f).Split(Path.DirectorySeparatorChar).Any(SkippedDirectories.Contains));

    private static bool IsExternal(string target) =>
        target.Contains("://", StringComparison.Ordinal) || target.StartsWith("mailto:", StringComparison.Ordinal);

    private static bool Exists(string directory, string target)
    {
        var path = Uri.UnescapeDataString(target.Split('#')[0]);
        if (path.Length == 0)
        {
            return true;
        }

        var full = path.StartsWith('/', StringComparison.Ordinal) ? Path.Combine(Root, path.TrimStart('/')) : Path.Combine(directory, path);
        return File.Exists(full) || Directory.Exists(full);
    }

    private static string Relative(string path) => Path.GetRelativePath(Root, path);

    /// <summary>A Markdown link or image target, with an optional title.</summary>
    [GeneratedRegex(@"\]\((?<target>[^)\s]+)(?:\s+""[^""]*"")?\)")]
    private static partial Regex MarkdownLink();

    /// <summary>A repository path into <c>docs/</c> cited in a source file.</summary>
    [GeneratedRegex(@"(?<![\w./-])docs/[\w./-]+\.md")]
    private static partial Regex DocsPath();

    /// <summary>A configuration key of the web app as the code spells it.</summary>
    [GeneratedRegex(@"(?<="")Daolicious(?::\w+)+(?="")")]
    private static partial Regex ConfigKey();

    /// <summary>An environment variable of the app or the ingest.</summary>
    [GeneratedRegex(@"\bDAOLICIOUS_[A-Z]+(?:_[A-Z]+)*")]
    private static partial Regex EnvironmentVariable();

    /// <summary>The ADR status line with one of the states the ADR README defines.</summary>
    [GeneratedRegex(@"^- Status: (proposed|accepted|superseded)")]
    private static partial Regex AdrStatus();

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "deploy")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
