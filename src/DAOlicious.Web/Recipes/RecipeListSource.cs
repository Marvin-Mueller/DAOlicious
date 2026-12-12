using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>The evaluated recipe list of the household for the party, as the recipe list shows it.</summary>
/// <param name="Recipes">Evaluated recipes, deleted ones left out.</param>
/// <param name="Extras">The household's own favourites, notes, categories and answers.</param>
public sealed record RecipeListSource(IReadOnlyList<RecipeListItem> Recipes, IReadOnlyDictionary<string, RecipeExtras> Extras)
{
    /// <summary>Loads the list: a plain query over precomputed verdicts (ADR 0001); deleted recipes stay hidden until the trash purges them (ADR 0013).</summary>
    public static RecipeListSource Load(IRecipeQuery query, RecipeExtrasStore store, ActiveAudience audience, bool showRed, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(audience);
        var extras = store.GetAll();
        var filter = new RecipeFilter(HideRed: !showRed, Audience: audience.Settings, Language: language);
        return new RecipeListSource(
            [.. query.Query(filter)
                .Where(r => !(extras.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))
                .Select(r => WithOwnImage(r, extras))],
            extras);
    }

    /// <summary>An own photo chosen as the recipe's picture, or the only picture, shows in the list and the shelves too.</summary>
    private static RecipeListItem WithOwnImage(RecipeListItem recipe, IReadOnlyDictionary<string, RecipeExtras> extras) =>
        extras.TryGetValue(recipe.Id, out var e) && RecipeImage.OwnShown(recipe.ImagePath, e) is { } own
            ? recipe with { ImagePath = RecipeImage.PhotoPath(own) }
            : recipe;
}
