using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Roadmap;

/// <summary>What the roadmap takes from the idea backlog.</summary>
public sealed record Backlog(
    IReadOnlyList<PlannedItem> Wishes,
    IReadOnlyList<PlannedItem> Decisions,
    IReadOnlyList<PlannedItem> Ideas,
    IReadOnlyList<WorkItem> InProgress);

/// <summary>
/// Reads <c>docs/automation/ideas.md</c> (format: <c>docs/automation/idea-finder.md</c>):
/// the tables "Maintainer wishes" (<c>| # | Slug | Wish | … |</c>), "Core track" and "Ready"
/// (<c>| Slug | Idea | … |</c>, each sorted by score, core first), the bullets of "Needs the maintainer" and of
/// "In progress" (<c>- #26 Week plan …</c>). Everything else is ignored, so new sections
/// or columns at the end do not break it. Pure and deterministic.
/// </summary>
public static partial class BacklogParser
{
    private const int MaxTitle = 60;
    private const int MaxPullTitle = 80;

    /// <summary>Parses the backlog; <paramref name="repository"/> builds links to pull requests.</summary>
    public static Backlog Parse(string? markdown, Uri repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        List<PlannedItem> wishes = [], decisions = [], ideas = [];
        List<WorkItem> work = [];
        var section = "";

        foreach (var raw in (markdown ?? "").Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                section = line[3..].Trim().ToUpperInvariant();
                continue;
            }

            if (section.StartsWith("MAINTAINER WISHES", StringComparison.Ordinal) && Row(line) is [_, var slug, var wish, ..]
                // A wish already being built shows up as a pull request.
                && !wish.Contains("in progress", StringComparison.OrdinalIgnoreCase))
            {
                wishes.Add(new PlannedItem(Slug(slug), Title(wish), PlanTag.Wish));
            }
            // "Core track" comes before "Ready" in the file and is built first (about 70 %).
            else if ((section.StartsWith("CORE TRACK", StringComparison.Ordinal) || section.StartsWith("READY", StringComparison.Ordinal))
                && Row(line) is [var slug2, var idea, ..])
            {
                ideas.Add(new PlannedItem(Slug(slug2), Title(idea), PlanTag.Idea));
            }
            else if (section.StartsWith("NEEDS THE MAINTAINER", StringComparison.Ordinal) && Bullet(line) is { } need)
            {
                decisions.Add(new PlannedItem("", Title(DatePrefix().Replace(need, "")), PlanTag.NeedsYou));
            }
            else if (section.StartsWith("IN PROGRESS", StringComparison.Ordinal) && Bullet(line) is { } running
                && PullBullet().Match(running) is { Success: true } m)
            {
                var number = int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
                work.Add(new WorkItem(number, Title(m.Groups["t"].Value), WorkStatus.Building, PullUrl(repository, number)));
            }
        }

        return new Backlog(wishes, decisions, ideas, work);
    }

    /// <summary>
    /// A short title for a glance: the bold part if there is one, otherwise the text up
    /// to the first colon, bracket, semicolon or comma; capped at about 60 characters on
    /// a word boundary. Markdown emphasis and code marks are removed.
    /// </summary>
    public static string ShortTitle(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var plain = text.Replace("`", "", StringComparison.Ordinal).Trim();
        var cut = Cut().Match(plain) is { Success: true } m ? plain[..m.Index] : plain;
        return Clip(cut, MaxTitle);
    }

    /// <summary>
    /// A whole title, without code marks and shortened at a word only when it is too long
    /// (80 characters by default).
    /// Pull request titles use this: cutting them at the first comma reads like a broken title.
    /// </summary>
    public static string Clip(string text, int max = MaxPullTitle)
    {
        ArgumentNullException.ThrowIfNull(text);
        var cut = text.Replace("`", "", StringComparison.Ordinal).Trim();
        if (cut.Length <= max)
        {
            return cut;
        }

        var space = cut.LastIndexOf(' ', max, StringComparison.Ordinal);
        return $"{cut[..(space > 0 ? space : max)].TrimEnd(',', ' ')}…";
    }

    /// <summary>Link to a pull request of the repository.</summary>
    public static Uri PullUrl(Uri repository, int number)
    {
        ArgumentNullException.ThrowIfNull(repository);
        return new Uri($"{repository.AbsoluteUri.TrimEnd('/')}/pull/{number.ToString(CultureInfo.InvariantCulture)}");
    }

    private static string Title(string cell) =>
        Bold().Match(cell) is { Success: true } b ? b.Groups[1].Value.Trim() : ShortTitle(cell.Replace("**", "", StringComparison.Ordinal));

    private static string Slug(string cell) => cell.Trim().Trim('`');

    /// <summary>Cells of a table body row; null for prose, the header and the separator.</summary>
    private static string[]? Row(string line)
    {
        if (!line.StartsWith('|', StringComparison.Ordinal) || line.StartsWith("|---", StringComparison.Ordinal))
        {
            return null;
        }

        var cells = line.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();
        return cells is ["#" or "Slug", ..] ? null : cells;
    }

    private static string? Bullet(string line) =>
        line.StartsWith("- ", StringComparison.Ordinal) ? line[2..].Trim() : null;

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@": | \(|; |, | — | - |\. ")]
    private static partial Regex Cut();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}\s*·\s*")]
    private static partial Regex DatePrefix();

    [GeneratedRegex(@"^#(?<n>\d+)\s+(?<t>.+)$")]
    private static partial Regex PullBullet();
}
