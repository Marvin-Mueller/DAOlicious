using DAOlicious.Web.News;

namespace DAOlicious.Web.Roadmap;

/// <summary>A feature that is live: the title of a "New" changelog entry and the day it shipped.</summary>
public sealed record LiveItem(DateOnly Date, string Title);

/// <summary>
/// "Live" on the roadmap page (ADR 0022): every titled "New" entry of the changelog,
/// newest first. The page shows the first <see cref="Shown"/> and folds the rest away,
/// like the backlog in "Planned"; nothing is dropped.
/// </summary>
public static class LiveList
{
    /// <summary>How many live features the page shows open; the rest is folded away.</summary>
    public const int Shown = 12;

    /// <summary>
    /// All titled "New" entries in catalog order (newest version first, file order within a
    /// version). Pure.
    /// </summary>
    public static IReadOnlyList<LiveItem> From(IEnumerable<ChangeVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        return [.. versions
            .SelectMany(v => v.Of(ChangeKind.New).Where(e => e.Title is not null).Select(e => new LiveItem(v.Date, e.Title!)))];
    }
}
