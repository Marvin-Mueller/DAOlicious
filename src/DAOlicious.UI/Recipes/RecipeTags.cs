using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Categories of a recipe (ADR 0012): the import suggests fixed keys (ingest
/// <c>categorize.py</c>, column <c>tags_json</c>); the household can replace them with its
/// own choice, including free words, stored in <see cref="RecipeExtras.Tags"/>.
/// </summary>
public static class RecipeTags
{
    /// <summary>Longest own category that is kept.</summary>
    public const int MaxLength = 30;

    /// <summary>Most categories one recipe keeps.</summary>
    public const int MaxCount = 12;

    /// <summary>Fixed category keys in menu order (same list as the ingest's <c>CATEGORIES</c>).</summary>
    public static readonly IReadOnlyList<string> Categories =
    [
        "fruehstueck", "vorspeise", "suppe", "salat", "hauptgericht", "beilage",
        "sauce", "dessert", "backen", "snack", "getraenk",
    ];

    /// <summary>The categories that apply: the household's choice when it made one, else the suggestion.</summary>
    public static IReadOnlyList<string> Effective(IReadOnlyList<string>? suggested, RecipeExtras? extras) =>
        extras?.Tags ?? suggested ?? [];

    /// <summary>true when <paramref name="tags"/> contains <paramref name="tag"/> (case-insensitive).</summary>
    public static bool Has(IEnumerable<string> tags, string tag) =>
        tags.Contains(tag, StringComparer.OrdinalIgnoreCase);

    /// <summary>Shown name: the localised name of a fixed key, an own category as written.</summary>
    public static TextRef Label(string tag) => tag switch
    {
        "fruehstueck" => new TextRef("Tag.Breakfast"),
        "vorspeise" => new TextRef("Tag.Starter"),
        "suppe" => new TextRef("Tag.Soup"),
        "salat" => new TextRef("Tag.Salad"),
        "hauptgericht" => new TextRef("Tag.Main"),
        "beilage" => new TextRef("Tag.Side"),
        "sauce" => new TextRef("Tag.Sauce"),
        "dessert" => new TextRef("Tag.Dessert"),
        "backen" => new TextRef("Tag.Baking"),
        "snack" => new TextRef("Tag.Snack"),
        "getraenk" => new TextRef("Tag.Drink"),
        _ => TextRef.Raw(tag),
    };

    /// <summary>
    /// Cleans a chosen set: trimmed, inner spaces collapsed, cut to <see cref="MaxLength"/>,
    /// no duplicates (case-insensitive), at most <see cref="MaxCount"/>; fixed keys first in menu order.
    /// </summary>
    public static IReadOnlyList<string> Clean(IEnumerable<string?> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        var cleaned = tags
            .Select(t => string.Join(' ', (t ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            .Select(t => t.Length > MaxLength ? t[..MaxLength].TrimEnd() : t)
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return [.. cleaned
            .OrderBy(t => Categories.Contains(t, StringComparer.Ordinal) ? IndexOf(t) : Categories.Count)
            .Take(MaxCount)];
    }

    /// <summary>Categories that occur in <paramref name="recipes"/>: fixed keys in menu order, then own ones A to Z.</summary>
    public static IReadOnlyList<string> InUse(
        IEnumerable<RecipeListItem> recipes, IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        var used = recipes
            .SelectMany(r => Effective(r.Tags, extras.GetValueOrDefault(r.Id)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return [.. used.OrderBy(IndexOf).ThenBy(t => t, StringComparer.CurrentCultureIgnoreCase)];
    }

    private static int IndexOf(string key)
    {
        for (var i = 0; i < Categories.Count; i++)
        {
            if (string.Equals(Categories[i], key, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return Categories.Count;
    }
}
