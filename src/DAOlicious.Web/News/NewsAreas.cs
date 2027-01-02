using DAOlicious.Web.Household;

namespace DAOlicious.Web.News;

/// <summary>
/// Which area of the app (ADR 0078) a news entry or a tour is about, read from where it
/// points: the page of its tour or spot, and for costs and nutrition, which live on other
/// areas' pages, the spot's target. An entry about an area the household switched off is
/// left out of the hint, the news page and the tour list; an entry without an area always shows.
/// </summary>
public static class NewsAreas
{
    /// <summary>Page prefix and its area; "/shopping" also covers "At home" and the markets below it.</summary>
    private static readonly (string Prefix, FeatureArea Area)[] Pages =
    [
        ("/week", FeatureArea.WeekPlan),
        ("/shopping", FeatureArea.Shopping),
        ("/eating-out", FeatureArea.EatingOut),
        ("/diary", FeatureArea.Diary),
    ];

    /// <summary>data-tour names of parts that belong to another area than their page.</summary>
    private static readonly (string Target, FeatureArea Area)[] Targets =
    [
        ("plan-budget", FeatureArea.Budget),
        ("shop-prices", FeatureArea.Budget),
        ("shop-kind", FeatureArea.Budget),
        ("nutrition", FeatureArea.Nutrition),
        ("person-list-score", FeatureArea.Nutrition),
    ];

    /// <summary>The area a page and spot target belong to, or null for the core.</summary>
    public static FeatureArea? Of(string? path, string? target)
    {
        foreach (var (name, area) in Targets)
        {
            if (string.Equals(target, name, StringComparison.Ordinal))
            {
                return area;
            }
        }

        foreach (var (prefix, area) in Pages)
        {
            if (path is not null && (path == prefix || path.StartsWith(prefix + "/", StringComparison.Ordinal)))
            {
                return area;
            }
        }

        return null;
    }

    /// <summary>The area a tour walks through (its start page), or null for the core.</summary>
    public static FeatureArea? Of(Tour tour)
    {
        ArgumentNullException.ThrowIfNull(tour);
        return Of(tour.StartPath, null);
    }

    /// <summary>The area of a news entry: its tour's, else its spot's; null for the core.</summary>
    public static FeatureArea? Of(ChangeEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Tours.Find(entry.Tour) is { } tour ? Of(tour) : Of(entry.Spot?.Path, entry.Spot?.Target);
    }

    /// <summary>True when the entry shows for a household with this choice.</summary>
    public static bool Shows(this FeatureAreaChoice choice, ChangeEntry entry)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return Of(entry) is not { } area || choice.Shows(area);
    }

    /// <summary>True when the tour shows for a household with this choice.</summary>
    public static bool Shows(this FeatureAreaChoice choice, Tour tour)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return Of(tour) is not { } area || choice.Shows(area);
    }
}
