using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>Which lines the adapted view (ADR 0034) leaves out: no substitute and not load-bearing.</summary>
public static class LeftOutLines
{
    /// <summary>
    /// No substitute and not load-bearing: "leave out". Only with a
    /// "why?" sheet to point at (<paramref name="reasons"/>), so the reason stays one tap away.
    /// </summary>
    public static bool Applies(FlaggedIngredientDto? flag, IReadOnlyList<FlaggedIngredientDto> reasons) =>
        flag is { SuggestedSubstitution: null } && reasons.Contains(flag)
        && !string.Equals(flag.Role, "Defining", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// How many lines, and foods only the steps name, the adapted view leaves out. A Yellow recipe whose only advice is to leave
    /// lines out has an adapted view too, without any substitute; a Red one has none.
    /// </summary>
    public static int CountOf(RecipeDetail recipe) => Marks(recipe).Count();

    /// <summary>
    /// The indexes of the lines the adapted view leaves out, by the same rule as the ingredient list, so the
    /// cooking mode drops the same lines as the recipe page. A line one person takes out as their own
    /// portion (its flag is in <paramref name="splits"/>) stays. Empty for Red.
    /// </summary>
    public static HashSet<int> IndexesOf(RecipeDetail recipe, IEnumerable<FlaggedIngredientDto>? splits = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Verdict == Verdict.Red ? [] :
        [
            .. IngredientMarks.Match(recipe.Ingredients, recipe.Flags).Index()
                .Where(m => Applies(m.Item, recipe.Flags) && splits?.Contains(m.Item) != true)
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
    /// The indexes of the lines of the stored recipe the adapted view for <paramref name="people"/>
    /// leaves out, so the shopping list buys what the recipe page shows. A line one of them only
    /// takes out of their own portion stays: the others eat it.
    /// </summary>
    public static HashSet<int> IndexesFor(RecipeDetail recipe, IReadOnlyList<ShoppingPerson> people)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(people);
        IReadOnlyList<IntoleranceSettings> settings = [.. people.Select(p => p.Settings)];
        IReadOnlyList<double> weights = [.. people.Select(p => p.Portion)];
        var evaluated = recipe.EvaluatedFor(settings);
        return IndexesOf(evaluated, [.. evaluated.Flags.Where(f => RecipeEvaluation.PickedSplitFor(evaluated, f, settings, weights) is not null)]);
    }

    /// <summary>The left-out foods with their reason, once each, so "Warum?" can open each one's sheet; empty for Red.</summary>
    public static IReadOnlyList<LeftOutReason> ReasonsOf(RecipeDetail recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return ReasonsOf(recipe.Ingredients, IngredientMarks.Match(recipe.Ingredients, recipe.Flags), [.. Marks(recipe).Distinct()]);
    }

    /// <summary>
    /// <paramref name="leftOut"/> under the recipe's own words: the lines of <paramref name="marks"/> that
    /// carry the flag. Two lines of one food ("Knoblauchzehe", "Knoblauchpulver") are both named.
    /// </summary>
    public static IReadOnlyList<LeftOutReason> ReasonsOf(
        IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<FlaggedIngredientDto?> marks, IReadOnlyList<FlaggedIngredientDto> leftOut)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(leftOut);
        return [.. leftOut.Select(flag => new LeftOutReason(flag, flag.HasLine
            ? string.Join(", ", WordsAt(lines, marks.Index().Where(m => m.Item == flag).Select(m => m.Index)))
            : flag.DisplayName))];
    }

    /// <summary>
    /// What the recipe calls the food of the lines at <paramref name="indexes"/>, once each and in its order: its
    /// own word, not the rating list's name, without the preparation behind it (<see cref="LineFood"/>).
    /// </summary>
    public static IReadOnlyList<string> WordsAt(IReadOnlyList<RecipeIngredientDto> lines, IEnumerable<int> indexes)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(indexes);
        return [.. indexes.Order().Select(i => LineFood.Of(lines[i])).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// What the adapted view goes without, by name: the lines at <paramref name="indexes"/> and the foods only
    /// the steps name, for a list that opens no reasons.
    /// </summary>
    public static IReadOnlyList<string> WordsOf(RecipeDetail recipe, IEnumerable<int> indexes)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return [.. WordsAt(recipe.Ingredients, indexes).Concat(InSteps(recipe).Select(f => f.DisplayName)).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The foods only the steps name (ADR 0097) that go like a line: the steps lose them.</summary>
    public static IEnumerable<FlaggedIngredientDto> InSteps(IReadOnlyList<FlaggedIngredientDto> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        return flags.Where(f => f.InStepsOnly && Applies(f, flags));
    }

    /// <summary>The same for a whole recipe; empty for Red, which has no adapted view.</summary>
    public static IEnumerable<FlaggedIngredientDto> InSteps(RecipeDetail recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Verdict == Verdict.Red ? [] : InSteps(recipe.Flags);
    }

    private static IEnumerable<FlaggedIngredientDto> Marks(RecipeDetail recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Verdict == Verdict.Red
            ? []
            : IngredientMarks.Match(recipe.Ingredients, recipe.Flags).Where(m => Applies(m, recipe.Flags)).OfType<FlaggedIngredientDto>()
                .Concat(InSteps(recipe.Flags));
    }
}

/// <summary>A food the adapted view leaves out.</summary>
/// <param name="Flag">Why it goes.</param>
/// <param name="Name">The recipe's own word for it ("Knoblauchzehe").</param>
public sealed record LeftOutReason(FlaggedIngredientDto Flag, string Name);
