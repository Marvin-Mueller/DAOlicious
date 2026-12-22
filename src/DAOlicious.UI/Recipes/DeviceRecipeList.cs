using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The recipe list over recipes already rated for a party on the device: the web's filters,
/// counts and order (<see cref="RecipeListView"/>). Of what the household keeps beside its
/// recipes only favourites and notes are on the device; the filters that need the rest (own
/// categories, stars, what is at home) are neither offered nor applied.
/// </summary>
/// <param name="rated">Every recipe, also those that do not fit.</param>
/// <param name="people">The party.</param>
/// <param name="month">The month for "in season".</param>
/// <param name="language">The language on show; null for the recipes' own.</param>
/// <param name="kept">What the household keeps with its recipes, by recipe.</param>
public sealed class DeviceRecipeList(
    IReadOnlyList<RecipeListItem> rated,
    IReadOnlyList<PersonProfile> people,
    int month,
    ContentLanguage? language = null,
    IReadOnlyDictionary<string, AppRecipeExtras>? kept = null)
{
    private readonly Dictionary<string, RecipeExtras> _extras =
        (kept ?? new Dictionary<string, AppRecipeExtras>()).ToDictionary(k => k.Key, k => new RecipeExtras(k.Key, k.Value.Favorite, Note: k.Value.Note), StringComparer.Ordinal);

    /// <summary>
    /// Someone in the party has dislikes: offer "only what everyone likes". Only in the recipes' own
    /// language: a dislike typed in another one is compared with the translated ingredient names,
    /// which the device does not have, so the filter would miss it.
    /// </summary>
    public bool OffersTastes => language?.IsOriginal != false && people.Any(p => p.Dislikes is { Count: > 0 });

    /// <summary>The recipes the view shows, in its order.</summary>
    /// <param name="view">Filters and order.</param>
    public IReadOnlyList<RecipeListItem> Shown(RecipeListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.Apply(Fitting(view), _extras, people, month);
    }

    /// <summary>Categories that occur among the recipes the view starts from.</summary>
    /// <param name="view">Filters and order.</param>
    public IReadOnlyList<string> Categories(RecipeListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return RecipeTags.InUse(Fitting(view), _extras);
    }

    /// <summary>Some recipe has a season: offer "in season".</summary>
    /// <param name="view">Filters and order.</param>
    public bool OffersSeason(RecipeListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.OnlyInSeason || rated.Any(r => r.Season?.Recipe is not null);
    }

    /// <summary>How many recipes each choice leaves.</summary>
    /// <param name="view">Filters and order.</param>
    public RecipeFilterCounts Counts(RecipeListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return RecipeFilterCounts.Of(view, Fitting(view), Categories(view), _extras, people, month, pantry: null);
    }

    private IReadOnlyList<RecipeListItem> Fitting(RecipeListView view) =>
        view.ShowRed ? rated : [.. rated.Where(r => r.Verdict != Verdict.Red)];
}
