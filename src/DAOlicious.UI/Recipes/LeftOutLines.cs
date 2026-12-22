using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Recipes;

/// <summary>Which lines the adapted view (ADR 0034) leaves out: no substitute and not load-bearing.</summary>
public static class LeftOutLines
{
    /// <summary>
    /// No substitute and not load-bearing: "leave out" or "leave out or use sparingly". Only with a
    /// "why?" sheet to point at (<paramref name="reasons"/>), so the reason stays one tap away.
    /// </summary>
    public static bool Applies(FlaggedIngredientDto? flag, IReadOnlyList<FlaggedIngredientDto> reasons) =>
        flag is { SuggestedSubstitution: null } && reasons.Contains(flag)
        && !string.Equals(flag.Role, "Defining", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// How many lines the adapted view leaves out. A Yellow recipe whose only advice is to leave
    /// lines out has an adapted view too, without any substitute; a Red one has none.
    /// </summary>
    public static int CountOf(RecipeDetail recipe) => Marks(recipe).Count();

    /// <summary>
    /// The indexes of the lines the adapted view leaves out, by the same rule as the ingredient list, so the
    /// cooking mode drops the same lines as the recipe page. A line one person takes out as their own
    /// portion (<paramref name="splits"/>) stays. Empty for Red.
    /// </summary>
    public static HashSet<int> IndexesOf(RecipeDetail recipe, IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit>? splits = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Verdict == Verdict.Red ? [] :
        [
            .. IngredientMarks.Match(recipe.Ingredients, recipe.Flags).Index()
                .Where(m => Applies(m.Item, recipe.Flags) && splits?.ContainsKey(m.Item!) != true)
                .Select(m => m.Index),
        ];
    }

    /// <summary>
    /// The names the left-out lines go by, so the steps of the adapted view can mark them
    /// (<see cref="AdaptedRecipe.MarkStep(string, AdaptedRecipe?, IReadOnlyList{string})"/>); empty for Red.
    /// </summary>
    public static IReadOnlyList<string> NamesOf(RecipeDetail recipe) =>
        [.. Marks(recipe).Distinct().SelectMany(AdaptedRecipe.NamesOf).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The reasons of the left-out lines, once each, so "Warum?" can open each one's sheet; empty for Red.</summary>
    public static IReadOnlyList<FlaggedIngredientDto> FlagsOf(RecipeDetail recipe) => [.. Marks(recipe).Distinct()];

    private static IEnumerable<FlaggedIngredientDto> Marks(RecipeDetail recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Verdict == Verdict.Red
            ? []
            : IngredientMarks.Match(recipe.Ingredients, recipe.Flags).Where(m => Applies(m, recipe.Flags)).OfType<FlaggedIngredientDto>();
    }
}
