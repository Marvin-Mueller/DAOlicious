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

    /// <summary>
    /// The stored recipe without the lines the adapted view for <paramref name="people"/> leaves out,
    /// and without their flags; the other flags stay, also those that are no problem for them. A line
    /// one of them only takes out of their own portion stays: the others eat it.
    /// </summary>
    public static RecipeDetail Without(RecipeDetail recipe, IReadOnlyList<ShoppingPerson> people)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(people);
        IReadOnlyList<IntoleranceSettings> settings = [.. people.Select(p => p.Settings)];
        IReadOnlyList<double> weights = [.. people.Select(p => p.Portion)];
        var evaluated = recipe.EvaluatedFor(settings);
        var shown = IngredientMarks.Match(evaluated.Ingredients, evaluated.Flags);
        var gone = IndexesOf(evaluated)
            .Where(i => RecipeEvaluation.PickedSplitFor(evaluated, shown[i]!, settings, weights, weights.Sum()) is null)
            .ToHashSet();
        if (gone.Count == 0)
        {
            return recipe;
        }

        var marks = IngredientMarks.Match(recipe.Ingredients, recipe.Flags);
        var flags = gone.Select(i => marks[i]).ToHashSet();
        return recipe with
        {
            Ingredients = [.. recipe.Ingredients.Index().Where(l => !gone.Contains(l.Index)).Select(l => l.Item)],
            Flags = [.. recipe.Flags.Where(f => !flags.Contains(f))],
        };
    }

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
