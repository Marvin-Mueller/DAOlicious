using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// A line whose portion the household takes out for this table (docs/plans/split-portion.md stage 2b).
/// </summary>
/// <param name="Point">Step and kind of the split.</param>
/// <param name="Affected">The people who get the separate portion.</param>
/// <param name="Portion">The substitute in their portion, or null when it goes without the line.</param>
/// <param name="Share">The affected people's share of the dish by portion weights (0 to 1).</param>
public sealed record PickedSplit(SplitPoint Point, IReadOnlyList<PersonProfile> Affected, SubstitutionDto? Portion, double Share);

/// <summary>
/// The split picks of a recipe (<see cref="RecipeDetail.SplitPicks"/>) applied to "Today for": the
/// recipe page shows such a line as the original for the others plus the portion, so the adapted
/// view neither replaces nor leaves it out. Same rule as the shopping list
/// (<see cref="RecipeEvaluation.PickedSplitFor"/>); runtime only compares stored facts.
/// </summary>
public static class SplitLines
{
    /// <summary>The picked splits per flag of a recipe already evaluated for <paramref name="audience"/>.</summary>
    public static IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit> Picked(RecipeDetail recipe, ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);
        if (recipe.SplitPicks is not { Count: > 0 })
        {
            return new Dictionary<FlaggedIngredientDto, PickedSplit>();
        }

        var weights = audience.People.Select(PortionFactors.Default.For).ToList();
        var picked = new Dictionary<FlaggedIngredientDto, PickedSplit>(ReferenceEqualityComparer.Instance);
        foreach (var flag in recipe.Flags)
        {
            if (RecipeEvaluation.PickedSplitFor(recipe, flag, audience.Settings, weights) is { } split)
            {
                picked[flag] = new PickedSplit(split.Point, [.. split.Affected.Select(i => audience.People[i])], split.Portion, split.Share);
            }
        }

        return picked;
    }

    /// <summary>
    /// The recipe without the flags whose portion is taken out, for the adapted view
    /// (<see cref="AdaptedRecipe.For"/>): the others keep the original line and steps.
    /// </summary>
    public static RecipeDetail WithoutPicked(RecipeDetail recipe, ActiveAudience audience)
    {
        var picked = Picked(recipe, audience);
        return picked.Count == 0 ? recipe : recipe with { Flags = [.. recipe.Flags.Where(f => !picked.ContainsKey(f))] };
    }
}
