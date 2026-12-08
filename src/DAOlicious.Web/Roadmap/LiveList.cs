using DAOlicious.Web.News;

namespace DAOlicious.Web.Roadmap;

/// <summary>The features that went live on one day: titles of that day's "New" changelog entries.</summary>
public sealed record LiveDay(DateOnly Date, IReadOnlyList<string> Titles);

/// <summary>
/// "Live" on the roadmap page (ADR 0022): every titled "New" entry of the changelog,
/// grouped by the day it shipped, newest day first. The page opens the newest day and
/// folds the older ones away; nothing is dropped.
/// </summary>
public static class LiveList
{
    /// <summary>
    /// Days with at least one titled "New" entry, newest first; titles in file order. Pure.
    /// </summary>
    public static IReadOnlyList<LiveDay> ByDay(IEnumerable<ChangeVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        return [.. versions
            .SelectMany(v => v.Of(ChangeKind.New).Where(e => e.Title is not null).Select(e => (v.Date, Title: e.Title!)))
            .GroupBy(x => x.Date)
            .OrderByDescending(g => g.Key)
            .Select(g => new LiveDay(g.Key, [.. g.Select(x => x.Title)]))];
    }
}
