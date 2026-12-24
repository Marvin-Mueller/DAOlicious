using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// A stored recipe as a sheet of paper prints it, for the menu and the cookbook: evaluated for the
/// people who eat it with the runtime rule only, like the recipe page. Never asks for a written
/// version, it only prints an accepted one.
/// </summary>
public sealed class PaperRecipes(RecipeExtrasStore extras, IImportJobScheduler jobs, DraftReading reading, IServiceProvider services)
{
    /// <summary>The recipe for <paramref name="party"/>; null when it is gone.</summary>
    /// <param name="number">Its number on paper.</param>
    /// <param name="id">The recipe.</param>
    /// <param name="image">Its photo.</param>
    /// <param name="party">Who eats.</param>
    /// <param name="weights">Portions each of them eats; null = one meal.</param>
    /// <param name="portions">Portions to scale the amounts to; null = as the recipe is written.</param>
    /// <param name="recipes">Reads the recipes.</param>
    /// <param name="language">The reader's language.</param>
    public MenuRecipe? Print(
        int number, string id, string? image, ActiveAudience party, IReadOnlyList<double>? weights, int? portions, IRecipeQuery recipes, ContentLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(recipes);
        if (recipes.GetById(id, language)?.EvaluatedFor(party.Settings) is not { } recipe)
        {
            return null;
        }

        var servings = extras.Get(id).Servings ?? recipe.Servings;
        var shown = portions ?? servings;
        var factor = portions is { } wanted ? Portions.Factor(servings, wanted) : 1;
        var adapted = AdaptedRecipe.For(SplitLines.WithoutPicked(recipe, party.People, party.Guests), factor);
        var written = adapted is not null
            && RecipeVariantEndpoints.StateFor(id, recipes, extras, party, jobs, reading, services.CurrentHousehold().Id) is { } state
                ? RecipeVariantEndpoints.AcceptedVersion(state, id, recipes, party)
                : null;
        return new MenuRecipe(
            number, image, recipe, written, adapted, party, SplitLines.Picked(recipe, party.People, party.Guests, weights, shown),
            servings is null ? null : shown, factor);
    }
}
