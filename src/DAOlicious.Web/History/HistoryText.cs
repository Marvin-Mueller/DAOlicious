using DAOlicious.Web.Diary;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.History;

/// <summary>How a history entry reads: the thing first, then what the app did with it.</summary>
public static class HistoryText
{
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
            { Source: HistorySource.Evening } => t["Evening.Visit"],
            { Source: HistorySource.Receipt } => t["History.Receipt"],
            _ => Names(entry, t),
        };
    }

    /// <summary>How many things it is about, shown beside <see cref="Icon"/>; null where there is nothing to count.</summary>
    public static int? Count(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Source switch
        {
            HistorySource.RecipeAdded or HistorySource.Meal or HistorySource.Slip or HistorySource.MenuRefit => null,
            HistorySource.Evening => Keys(entry, "plan", c => c.After is not null),
            HistorySource.RecipeOnList or HistorySource.WeekOnList => Keys(entry, "list", IsBought),
            HistorySource.Receipt => Keys(entry, "prices", c => c.After is not null),
            HistorySource.Cooked => Keys(entry, "pantry", _ => true),
            HistorySource.PutAway or HistorySource.Scan or HistorySource.Restock or HistorySource.None or _ => Foods(entry).Count,
        };
    }

    /// <summary>What the app did, in words for whom the symbol says nothing: "6 auf der Einkaufsliste".</summary>
    public static string What(HistoryEntry entry, Texts t)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(t);
        return entry.Source switch
        {
            HistorySource.RecipeAdded => t["History.Recipe"],
            HistorySource.RecipeOnList or HistorySource.WeekOnList => t["History.OnList.Count", Count(entry) ?? 0],
            HistorySource.Receipt => t.Plural("History.Prices", Count(entry) ?? 0),
            HistorySource.Cooked => t["History.Used.Count", Count(entry) ?? 0],
            HistorySource.Meal => t["History.Diary"],
            HistorySource.Slip => t["History.Slip"],
            HistorySource.Evening => t.Plural("History.Evening", Count(entry) ?? 0),
            HistorySource.MenuRefit => t["History.Refit"],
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
            HistorySource.Slip => "stamp",
            HistorySource.Evening or HistorySource.MenuRefit => "users",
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
            { Source: HistorySource.Evening or HistorySource.MenuRefit } => Planning.MealPlanEndpoints.WeekUrl(DayOf(entry) ?? DateOnly.FromDateTime(entry.At.UtcDateTime)),
            { Source: HistorySource.Scan } when entry.Changes.Any(c => c.Store == "pantry") => PantryEndpoints.PagePath,
            _ => ShoppingEndpoints.PagePath,
        };
    }

    /// <summary>The day of the occasion an evening named.</summary>
    private static DateOnly? DayOf(HistoryEntry entry) =>
        entry.Changes.FirstOrDefault(c => c.Store == "occasions" && c.After is not null)?.After is { ValueKind: System.Text.Json.JsonValueKind.Object } row && row.TryGetProperty("day", out var day)
            ? Planning.MealPlanEndpoints.ParseDay(day.GetString())
            : null;

    /// <summary>A left-out line is kept with the recipe but not bought, so it does not count.</summary>
    private static bool IsBought(HistoryChange change) =>
        change.After is not null && !HistoryPlanner.IsLeftOut(change);

    private static int Keys(HistoryEntry entry, string store, Func<HistoryChange, bool> counts) =>
        entry.Changes.Where(c => c.Store == store && counts(c)).Select(c => c.Key).Distinct(StringComparer.Ordinal).Count();

    /// <summary>The foods it is about, by name, in the order they came.</summary>
    public static IReadOnlyList<string> Foods(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return [.. entry.Changes.Where(c => c.After is not null).Select(HistoryPlanner.NameOf)
            .Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static string Names(HistoryEntry entry, Texts t) =>
        Foods(entry) is { Count: > 0 } foods ? string.Join(", ", foods) : t["History.Title"];
}
