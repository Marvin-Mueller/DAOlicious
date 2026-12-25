using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// What a cooked recipe used from the pantry (docs/features/pantry.md point 4), for the last
/// screen of the cooking mode and for taking it out (<see cref="CookFinish"/>). Runtime path:
/// stored recipe and file reads, no scoring.
/// </summary>
public static class PantryCooked
{
    /// <summary>
    /// The lines a recipe used when cooked for "Today for", exactly as the cooking mode shows
    /// them (<see cref="Components.Pages.CookingMode"/>): evaluated for the party, scaled by the
    /// party's portions (fractions kept), adapted unless cooked as written
    /// (<paramref name="version"/> "original"; Red recipes are never adapted).
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> Lines(RecipeDetail stored, ActiveAudience audience, int? servings, string? version)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(audience);
        var recipe = stored.EvaluatedFor(audience.Settings);
        var factor = Portions.Factor(servings ?? recipe.Servings, audience.Portions);
        if (RecipeVersion.AsWritten(version))
        {
            return Pantry.Cooked(recipe, factor, null);
        }

        var splits = SplitLines.Picked(recipe, audience.People, audience.Guests);
        var takenOut = SplitLines.Marks(recipe, splits).Index()
            .Where(m => m.Item is not null && splits.ContainsKey(m.Item))
            .ToDictionary(m => m.Index, m => new PortionTakenOut(splits[m.Item!].Share, splits[m.Item!].Portion));
        return Pantry.Cooked(recipe, factor, AdaptedView.For(recipe, audience.People, factor, audience.Guests).Swaps, takenOut);
    }

    /// <summary>The pantry rows the cooked lines use, for the last screen (finishing recomputes them under the lock).</summary>
    public static IReadOnlyList<PantryUse> Uses(IReadOnlyList<ShoppingEntry> cooked, PantryStore pantry)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        var stock = pantry.All();
        return stock.Count == 0 ? [] : Pantry.Used(stock, cooked);
    }
}
