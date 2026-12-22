using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The recipe list over recipes already rated for a party on the device: the web's filters,
/// counts and order (<see cref="RecipeListView"/>). What the household keeps beside its recipes
/// (hearts, own categories, stars, what is at home) is not on the device yet, so the filters that
/// need it are neither offered nor applied.
/// </summary>
/// <param name="rated">Every recipe, also those that do not fit.</param>
/// <param name="people">The party.</param>
/// <param name="month">The month for "in season".</param>
public sealed class DeviceRecipeList(IReadOnlyList<RecipeListItem> rated, IReadOnlyList<PersonProfile> people, int month)
{
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    /// <summary>Someone in the party has dislikes: offer "only what everyone likes".</summary>
    public bool OffersTastes => people.Any(p => p.Dislikes is { Count: > 0 });

    /// <summary>The recipes the view shows, in its order.</summary>
    /// <param name="view">Filters and order.</param>
    public IReadOnlyList<RecipeListItem> Shown(RecipeListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.Apply(Fitting(view), NoExtras, people, month);
    }

    /// <summary>Categories that occur among the recipes the view starts from.</summary>
    /// <param name="view">Filters and order.</param>
    public IReadOnlyList<string> Categories(RecipeListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return RecipeTags.InUse(Fitting(view), NoExtras);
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
        return RecipeFilterCounts.Of(view, Fitting(view), Categories(view), NoExtras, people, month, pantry: null);
    }

    private IReadOnlyList<RecipeListItem> Fitting(RecipeListView view) =>
        view.ShowRed ? rated : [.. rated.Where(r => r.Verdict != Verdict.Red)];
}
