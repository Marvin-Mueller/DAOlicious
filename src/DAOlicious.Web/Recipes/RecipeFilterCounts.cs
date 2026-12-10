using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// How many recipes each choice in the filter sheet would leave, with everything else as it is
/// (wish 49k, docs/features/filter-counts.md). One <see cref="RecipeListView.Count"/> per choice
/// over the already evaluated list: stored fields only, no lookup, no scoring (ADR 0001).
/// </summary>
/// <param name="Total">Recipes the current choice shows.</param>
/// <param name="Options">Count per choice, keyed by the form field as <c>name=value</c> (<see cref="Key"/>).</param>
public sealed record RecipeFilterCounts(int Total, IReadOnlyDictionary<string, int> Options)
{
    /// <summary>No counts (the list could not be loaded).</summary>
    public static readonly RecipeFilterCounts None = new(0, new Dictionary<string, int>(StringComparer.Ordinal));

    /// <summary>Key of a choice: the form field and its value, as the browser would send it.</summary>
    public static string Key(string name, string value) => $"{name}={value}";

    /// <summary>Count for a choice; null when it is not counted (the chip then shows none).</summary>
    public int? For(string name, string value) =>
        Options.TryGetValue(Key(name, value), out var count) ? count : null;

    /// <summary>Counts every choice of the sheet for the view as it is now.</summary>
    /// <param name="view">The current list view (search, filters; the order does not matter).</param>
    /// <param name="recipes">The evaluated list (red already hidden unless "Alle" is chosen).</param>
    /// <param name="categories">Categories the sheet offers.</param>
    /// <param name="extras">The household's favourites, categories and answers.</param>
    /// <param name="people">The party.</param>
    /// <param name="month">Month for "in season".</param>
    /// <param name="pantry">What is at home.</param>
    public static RecipeFilterCounts Of(
        RecipeListView view,
        IReadOnlyList<RecipeListItem> recipes,
        IReadOnlyList<string> categories,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PersonProfile>? people,
        int? month,
        IReadOnlyList<PantryItem>? pantry)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(categories);
        var options = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(string name, string value, RecipeListView choice)
        {
            options[Key(name, value)] = choice.Count(recipes, extras, people, month, pantry);
        }

        Add("zeit", "", view with { MaxMinutes = null });
        foreach (var minutes in RecipeListView.TimeOptions)
        {
            Add("zeit", minutes.ToString(System.Globalization.CultureInfo.InvariantCulture), view with { MaxMinutes = minutes });
        }

        Add("kategorie", "", view with { Category = null });
        foreach (var category in categories)
        {
            Add("kategorie", category, view with { Category = category });
        }

        Add("ernaehrung", "", view with { Diet = null });
        foreach (var (diet, value, _) in RecipeListView.DietOptions)
        {
            Add("ernaehrung", value, view with { Diet = diet });
        }

        Add("schmeckt", "1", view with { OnlyLiked = true });
        Add("favoriten", "1", view with { OnlyFavorites = true });
        Add("saison", "1", view with { OnlyInSeason = true });
        Add(RecipeListView.PantryParam, "1", view with { FromPantry = true });
        Add("vertragen", "1", view with { OnlyTriedByAll = true });

        return new RecipeFilterCounts(view.Count(recipes, extras, people, month, pantry), options);
    }
}
