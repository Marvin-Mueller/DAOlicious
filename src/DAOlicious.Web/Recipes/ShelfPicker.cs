using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>Which photo shelf at the top of the recipe list (wish 49h).</summary>
public enum ShelfKind
{
    /// <summary>Fits everyone of "Today for" as it is (green, checked).</summary>
    Fits = 0,

    /// <summary>Ready within <see cref="ShelfPicker.QuickMinutes"/> minutes.</summary>
    Quick = 1,

    /// <summary>The main ingredients are fresh this month (ADR 0039).</summary>
    Season = 2,

    /// <summary>On the week plan in the last <see cref="ShelfPicker.LatelyDays"/> days, newest first.</summary>
    Lately = 3,
}

/// <summary>One shelf: its kind, its recipes and the address of the full list behind its chevron (null = none).</summary>
public sealed record RecipeShelf(ShelfKind Kind, IReadOnlyList<RecipeListItem> Recipes, string? More);

/// <summary>One category as a photo tile: its key, the recipe whose photo stands for it, how many recipes it has.</summary>
public sealed record CategoryTile(string Tag, RecipeListItem Cover, int Count);

/// <summary>
/// Photo shelves and category tiles at the top of the recipe list (wish 49h,
/// docs/plans/look-and-feel.md). Pure and cheap: picks from the list as already evaluated for
/// "Today for", in its order (no scoring, ADR 0001). Only recipes with a photo and never
/// "Passt nicht" go on a shelf; the plain list below stays complete.
/// </summary>
public static class ShelfPicker
{
    /// <summary>Anchor of the plain list below the shelves: "Fits" has no filter of its own, its chevron jumps there.</summary>
    public const string ListAnchor = "alle-rezepte";

    /// <summary>Most cards on one shelf.</summary>
    public const int MaxCards = 10;

    /// <summary>Fewest cards that make a shelf worth showing.</summary>
    public const int MinCards = 2;

    /// <summary>The limit of "Quick", the same as the first time filter.</summary>
    public const int QuickMinutes = 30;

    /// <summary>How far back "Cooked lately" looks on the week plan.</summary>
    public const int LatelyDays = 28;

    /// <summary>Most category tiles.</summary>
    public const int MaxTiles = 8;

    /// <summary>Fewest category tiles that make the row worth showing.</summary>
    public const int MinTiles = 2;

    /// <summary>Shelves show only on the plain list: no search, no filter, the default order.</summary>
    public static bool Shows(RecipeListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return !view.HasQuery && view.FilterCount == 0 && view.Sort == RecipeSort.Fit;
    }

    /// <summary>The shelves worth showing, in a fixed order; empty when none has enough photos.</summary>
    /// <param name="recipes">The list as shown, best fit first.</param>
    /// <param name="view">The list view, for the chevron links.</param>
    /// <param name="month">This month (1 to 12), for "In season".</param>
    /// <param name="plan">The household's week plan, for "Cooked lately".</param>
    /// <param name="today">The household's local day.</param>
    public static IReadOnlyList<RecipeShelf> Pick(
        IReadOnlyList<RecipeListItem> recipes, RecipeListView view, int month, IReadOnlyList<PlannedMeal> plan, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(plan);
        var withPhoto = recipes.Where(OnShelf).ToList();
        var byId = withPhoto.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var lately = plan
            .Where(m => m.Day < today && m.Day >= today.AddDays(-LatelyDays) && !m.Leftovers)
            .OrderByDescending(m => m.Day)
            .Select(m => byId.GetValueOrDefault(m.RecipeId))
            .OfType<RecipeListItem>()
            .DistinctBy(r => r.Id);

        RecipeShelf[] shelves =
        [
            Shelf(ShelfKind.Fits, withPhoto.Where(r => r.Verdict == Verdict.Green && !r.Uncertain), "#" + ListAnchor),
            Shelf(ShelfKind.Quick, withPhoto.Where(r => r.TotalTimeMinutes <= QuickMinutes), (view with { MaxMinutes = QuickMinutes }).Url()),
            Shelf(ShelfKind.Season, withPhoto.Where(r => r.Season?.InSeason(month) == true), (view with { OnlyInSeason = true }).Url()),
            Shelf(ShelfKind.Lately, lately, null),
        ];
        return [.. shelves.Where(s => s.Recipes.Count >= MinCards)];
    }

    /// <summary>
    /// The categories in use as photo tiles: each with the first recipe of the list in it that has
    /// a photo, preferring one no other tile uses yet; empty when fewer than <see cref="MinTiles"/> have a photo.
    /// </summary>
    public static IReadOnlyList<CategoryTile> Tiles(
        IReadOnlyList<RecipeListItem> recipes, IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var tiles = new List<CategoryTile>();
        foreach (var tag in RecipeTags.InUse(recipes, extras))
        {
            var inTag = recipes.Where(r => RecipeTags.Has(RecipeTags.Effective(r.Tags, extras.GetValueOrDefault(r.Id)), tag)).ToList();
            var photos = inTag.Where(OnShelf).ToList();
            if ((photos.FirstOrDefault(r => !used.Contains(r.Id)) ?? photos.FirstOrDefault()) is not { } cover)
            {
                continue;
            }

            _ = used.Add(cover.Id);
            tiles.Add(new CategoryTile(tag, cover, inTag.Count));
            if (tiles.Count == MaxTiles)
            {
                break;
            }
        }

        return tiles.Count >= MinTiles ? tiles : [];
    }

    private static bool OnShelf(RecipeListItem recipe) =>
        !string.IsNullOrWhiteSpace(recipe.ImagePath) && recipe.Verdict != Verdict.Red;

    private static RecipeShelf Shelf(ShelfKind kind, IEnumerable<RecipeListItem> recipes, string? more) =>
        new(kind, [.. recipes.Take(MaxCards)], more);
}
