using System.Text.RegularExpressions;

namespace DAOlicious.Web.Roadmap;

/// <summary>Why a planned item is on the board (only Wish and NeedsYou get a visible tag).</summary>
public enum PlanTag
{
    /// <summary>A scored idea from the backlog ("Ready").</summary>
    Idea = 0,

    /// <summary>One of the maintainer wishes: always built first.</summary>
    Wish = 1,

    /// <summary>Waits for a decision by the owner ("Needs the maintainer").</summary>
    NeedsYou = 2,
}

/// <summary>State of an open pull request, in the order the board lists them.</summary>
public enum WorkStatus
{
    /// <summary>Label <c>auto:needs-human</c>: the owner has to decide or act.</summary>
    NeedsYou = 0,

    /// <summary>Label <c>auto:changes-requested</c>: the review asked for changes.</summary>
    Rework = 1,

    /// <summary>Ready and waiting for (or in) review.</summary>
    InReview = 2,

    /// <summary>Draft: still being built.</summary>
    Building = 3,
}

/// <summary>A feature that is planned but not started.</summary>
public sealed record PlannedItem(string Slug, string Title, PlanTag Tag);

/// <summary>A feature being built: one open pull request.</summary>
/// <param name="Slug">Backlog slug from the branch <c>auto/&lt;slug&gt;</c>; empty for other branches.</param>
public sealed record WorkItem(int Number, string Title, WorkStatus Status, Uri Url, string Slug = "");

/// <summary>An open pull request as GitHub reports it (only the fields the board needs).</summary>
public sealed record PullRequestInfo(int Number, string Title, bool Draft, Uri Url, string HeadRef, IReadOnlyList<string> Labels);

/// <summary>
/// "Planned" and "In progress" of the roadmap page. "Live" comes from the changelog
/// (<see cref="News.NewsCatalog"/>), which ships with the app.
/// </summary>
/// <param name="Planned">Everything planned: decisions and wishes first, then every free idea by score.</param>
/// <param name="MoreIdeas">How many of the last <paramref name="Planned"/> items the page folds away behind "show all".</param>
/// <param name="InProgress">Open pull requests, the ones that need the owner first.</param>
/// <param name="BacklogRead">False while the backlog has never been read: "Planned" is unknown, not empty.</param>
public sealed partial record RoadmapBoard(IReadOnlyList<PlannedItem> Planned, int MoreIdeas, IReadOnlyList<WorkItem> InProgress, bool BacklogRead = true)
{
    /// <summary>How many ready ideas the board shows open; the rest is folded away.</summary>
    public const int IdeasShown = 8;

    /// <summary>
    /// Combines the backlog (<c>docs/automation/ideas.md</c>) with the open pull requests.
    /// An idea that already has a pull request on <c>auto/&lt;slug&gt;</c> is in progress,
    /// not planned. Without pull requests (GitHub unreachable) the backlog's own
    /// "In progress" list stands in, linked below <paramref name="repository"/>.
    /// Pure and deterministic.
    /// </summary>
    public static RoadmapBoard Build(string? ideasMarkdown, IReadOnlyList<PullRequestInfo>? pulls, Uri repository)
    {
        var backlog = BacklogParser.Parse(ideasMarkdown, repository);
        // auto/<slug>, and adopted branches auto/adopt-<n>-<slug>.
        var reserved = (pulls ?? [])
            .Select(SlugOf)
            .Where(s => s.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

        bool Free(PlannedItem i)
        {
            return i.Slug.Length == 0 || !reserved.Contains(i.Slug);
        }

        var ideas = backlog.Ideas.Where(Free).ToList();
        List<PlannedItem> planned =
        [
            .. backlog.Decisions,
            .. backlog.Wishes.Where(Free),
            .. ideas,
        ];

        var work = pulls is null
            ? backlog.InProgress
            : [.. pulls.Where(IsFeature).Select(ToWork).OrderBy(w => w.Status).ThenByDescending(w => w.Number)];

        return new RoadmapBoard(planned, Math.Max(0, ideas.Count - IdeasShown), work, ideasMarkdown is not null);
    }

    /// <summary>Status of a pull request from its labels and draft flag.</summary>
    public static WorkStatus StatusOf(PullRequestInfo pull)
    {
        ArgumentNullException.ThrowIfNull(pull);
        bool Has(string label)
        {
            return pull.Labels.Contains(label, StringComparer.Ordinal);
        }

        if (Has("auto:needs-human"))
        {
            return WorkStatus.NeedsYou;
        }

        if (Has("auto:changes-requested"))
        {
            return WorkStatus.Rework;
        }

        var ready = Has("auto:review-requested") || !pull.Draft;
        return ready ? WorkStatus.InReview : WorkStatus.Building;
    }

    /// <summary>Backlog runs of the idea agent change only the list itself, they are not features.</summary>
    private static bool IsFeature(PullRequestInfo pull) =>
        !pull.HeadRef.StartsWith("auto/ideas", StringComparison.Ordinal);

    private static WorkItem ToWork(PullRequestInfo pull) =>
        new(pull.Number, BacklogParser.Clip(pull.Title), StatusOf(pull), pull.Url, SlugOf(pull));

    /// <summary>Backlog slug of a pull request: <c>auto/&lt;slug&gt;</c> or <c>auto/adopt-&lt;n&gt;-&lt;slug&gt;</c>; empty otherwise.</summary>
    private static string SlugOf(PullRequestInfo pull) =>
        pull.HeadRef.StartsWith("auto/", StringComparison.Ordinal) ? Adopted().Replace(pull.HeadRef["auto/".Length..], "") : "";

    [GeneratedRegex(@"^adopt-\d+-")]
    private static partial Regex Adopted();
}
