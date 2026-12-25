using DAOlicious.Web.Diary;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.History;

/// <summary>How a history entry reads: the thing first, then what the app did with it.</summary>
public static class HistoryText
{
    /// <summary>Names shown before the rest is only counted.</summary>
    private const int Named = 3;

    /// <summary>The thing: the recipe, the market, the meal or the first few foods.</summary>
    public static string Title(HistoryItem item, Texts t)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(t);
        return item.Meal ?? Title(item.Entry, t);
    }

    /// <summary>The thing, without what only the diary knows.</summary>
    public static string Title(HistoryEntry entry, Texts t)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(t);
        return entry switch
        {
            { Title: { Length: > 0 } title } => title,
            { Source: HistorySource.RecipeAdded } => t["History.Recipe"],
            { Source: HistorySource.Meal } => t["History.Meal"],
            { Source: HistorySource.WeekOnList } => t["Nav.Plan"],
            { Source: HistorySource.Receipt } => t["History.Receipt"],
            _ => Names(entry, t),
        };
    }

    /// <summary>What the app did: "6 auf die Einkaufsliste".</summary>
    public static string What(HistoryEntry entry, Texts t)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(t);
        return entry.Source switch
        {
            HistorySource.RecipeAdded => t["History.Recipe"],
            HistorySource.RecipeOnList or HistorySource.WeekOnList =>
                t["History.OnList.Count", Keys(entry, "list", c => c.After is not null)],
            HistorySource.Receipt => t.Plural("History.Prices", Keys(entry, "prices", c => c.After is not null)),
            HistorySource.Cooked => t["History.Used.Count", Keys(entry, "pantry", _ => true)],
            HistorySource.Meal => t["History.Diary"],
            HistorySource.Restock => t["History.Restock"],
            HistorySource.PutAway or HistorySource.Scan or HistorySource.None or _ => entry.Changes.Any(c => c.Store == "pantry") ? t["History.ToPantry"] : t["History.OnList"],
        };
    }

    /// <summary>Line icon where there is no picture.</summary>
    public static string Icon(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Source switch
        {
            HistorySource.RecipeAdded => "recipes",
            HistorySource.Receipt => "receipt",
            HistorySource.Cooked => "utensils",
            HistorySource.Restock => "refresh",
            HistorySource.Meal => "notebook",
            HistorySource.PutAway => "home",
            HistorySource.RecipeOnList or HistorySource.WeekOnList or HistorySource.Scan or HistorySource.None or _ =>
                entry.Changes.Any(c => c.Store == "pantry") ? "home" : "bag",
        };
    }

    /// <summary>Where the thing is now.</summary>
    public static string Href(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry switch
        {
            { Source: HistorySource.RecipeAdded, RecipeId: { } id } => RecipeEndpoints.RecipePath(id),
            { Source: HistorySource.Meal, PersonId: { } person } => DiaryEndpoints.PageHref(person),
            { Source: HistorySource.Cooked or HistorySource.PutAway } => PantryEndpoints.PagePath,
            { Source: HistorySource.Scan } when entry.Changes.Any(c => c.Store == "pantry") => PantryEndpoints.PagePath,
            _ => ShoppingEndpoints.PagePath,
        };
    }

    private static int Keys(HistoryEntry entry, string store, Func<HistoryChange, bool> counts) =>
        entry.Changes.Where(c => c.Store == store && counts(c)).Select(c => c.Key).Distinct(StringComparer.Ordinal).Count();

    private static string Names(HistoryEntry entry, Texts t)
    {
        List<string> names = [.. entry.Changes.Where(c => c.After is not null).Select(HistoryPlanner.NameOf)
            .Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];
        return names.Count switch
        {
            0 => t["History.Title"],
            <= Named => string.Join(", ", names),
            _ => t["History.More", string.Join(", ", names.Take(Named)), names.Count - Named],
        };
    }
}
