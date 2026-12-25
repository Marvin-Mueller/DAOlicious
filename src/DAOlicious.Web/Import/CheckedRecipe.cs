using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>What the check found on an ingredient line, for the page of the recipe taking shape.</summary>
/// <param name="Line">The line as the recipe writes it.</param>
/// <param name="Tone"><c>stop</c> when it alone rules the recipe out, else <c>warn</c>.</param>
/// <param name="Swap">What takes its place; null when nothing does.</param>
/// <param name="Icon">The substitute's picture, if there is a fitting one.</param>
public sealed record CheckedFood(string Line, string Tone, string? Swap, string? Icon);

/// <summary>
/// A just added recipe as today's party sees it (<c>js/import-activity.js</c> lets it light up): the
/// verdict's colour (<c>VerdictText.Tone</c>) and words, and the lines it is about.
/// </summary>
/// <param name="Tone">The verdict's colour.</param>
/// <param name="Label">The verdict in words.</param>
/// <param name="Foods">The flagged lines, empty when nothing is wrong; null when a flag finds no line.</param>
public sealed record CheckedRecipe(string Tone, string Label, IReadOnlyList<CheckedFood>? Foods)
{
    /// <summary>The result for <paramref name="recipe"/>, which was evaluated for the party already.</summary>
    public static CheckedRecipe Of(RecipeDetail recipe, Texts t)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(t);
        var marks = IngredientMarks.Match(recipe.Ingredients, recipe.Flags);
        var foods = recipe.Ingredients.Zip(marks)
            .Where(static line => line.Second is not null)
            .Select(static line => Food(line.First.RawText, line.Second!));
        return new CheckedRecipe(VerdictText.Tone(recipe.Verdict), t.Label(recipe.Verdict, recipe.Uncertain),
            IngredientMarks.Unmarked(marks, recipe.Flags).Any() ? null : [.. foods]);
    }

    private static CheckedFood Food(string line, FlaggedIngredientDto flag)
    {
        var tone = RecipeEvaluation.Blocks(flag) ? "stop" : "warn";
        // The same food without the trait ("check the label") takes nobody's place.
        return flag.SuggestedSubstitution is { LabelCheck: false, ToDisplay.Length: > 0 } swap
            ? new CheckedFood(line, tone, swap.ToDisplay.Split('(')[0].Trim(), swap.Icon)
            : new CheckedFood(line, tone, null, null);
    }
}
