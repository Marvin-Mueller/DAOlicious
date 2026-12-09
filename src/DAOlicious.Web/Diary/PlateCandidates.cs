using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Which of the household's own recipes the meal sheet offers first and a plate photo may
/// match (wish 38b, docs/features/plate-photo.md). Pure: callers pass what is stored (plan, extras, diary, titles).
/// </summary>
public static class PlateCandidates
{
    /// <summary>Most recipes sent with one photo.</summary>
    public const int MaxRecipes = 150;

    /// <summary>Most ingredient names sent per recipe.</summary>
    public const int MaxIngredients = 8;

    /// <summary>How far back a logged meal makes a recipe a likely candidate.</summary>
    public const int RecentDays = 30;

    /// <summary>
    /// Recipes cooked on <paramref name="day"/>: someone answered "Tolerated it?" or gave stars
    /// for it that day (the cooking mode's last screen asks both). No separate "cooked" log.
    /// </summary>
    public static IReadOnlyList<string> CookedOn(IReadOnlyDictionary<string, RecipeExtras> extras, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(extras);
        return [.. extras.Values
            .Where(e => e.DeletedAt is null
                && ((e.Tried?.Any(t => t.On == day) ?? false) || (e.Ratings?.Any(r => r.On == day) ?? false)))
            .Select(e => e.RecipeId)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Recipe ids in the order a photo is matched against: planned today, cooked today,
    /// favourites, logged in the last <see cref="RecentDays"/> days (newest first), then the rest
    /// by title. Only ids of <paramref name="all"/> (id, title), each once, at most <see cref="MaxRecipes"/>.
    /// </summary>
    public static IReadOnlyList<string> Order(
        IEnumerable<string> planned,
        IEnumerable<string> cooked,
        IEnumerable<string> favorites,
        IEnumerable<string> recent,
        IEnumerable<(string Id, string Title)> all)
    {
        ArgumentNullException.ThrowIfNull(planned);
        ArgumentNullException.ThrowIfNull(cooked);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(recent);
        ArgumentNullException.ThrowIfNull(all);
        var known = all.ToList();
        var ids = known.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var rest = known.OrderBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Id, StringComparer.Ordinal).Select(r => r.Id);
        return [.. planned.Concat(cooked).Concat(favorites).Concat(recent).Concat(rest)
            .Where(ids.Contains)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxRecipes)];
    }

    /// <summary>
    /// Recipe ids from a person's meals since <paramref name="since"/>, newest first.
    /// <paramref name="localDate"/> turns an entry's time into the household's day.
    /// </summary>
    public static IReadOnlyList<string> LoggedSince(IEnumerable<DiaryEntry> entries, DateOnly since, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        return [.. entries
            .Where(e => e is { Kind: DiaryKind.Meal, RecipeId: not null } && localDate(e.At) >= since)
            .OrderByDescending(e => e.At)
            .Select(e => e.RecipeId!)
            .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Ingredient names sent for a recipe: distinct, non-empty, at most <see cref="MaxIngredients"/>.</summary>
    public static IReadOnlyList<string> Ingredients(IEnumerable<string?> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return [.. names
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxIngredients)];
    }
}
