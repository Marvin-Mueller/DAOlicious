using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The recipe as plain text for messengers and notes, in the reader's language: title,
/// traffic light for the chosen party, ingredients with the same short action as the
/// ingredient list ("200 ml Rahm → Laktosefreier Rahm"), steps and the source.
/// Reads the recipe as already evaluated for the party; no lookup, no scoring.
/// </summary>
public static class RecipeShareText
{
    /// <summary>
    /// Builds the share text; <paramref name="audience"/> is the rendered party label.
    /// <paramref name="legacy"/> is true when the page shows the old-rating warning; the
    /// text then carries the same caveat, because it leaves the app without that warning.
    /// <paramref name="line"/> renders an ingredient line as the page shows it (amounts
    /// scaled to the portions); without it the imported text is used.
    /// <paramref name="adapted"/> is the adapted view when the page shows it (ADR 0034): its
    /// changed lines and its steps replace the recipe's, so the text says what the page says.
    /// <paramref name="book"/> is the cookbook it comes from (docs/features/cookbook-pages.md): the text then names the
    /// book instead of the steps, which stay in the book.
    /// <paramref name="splits"/> are the portions taken out (docs/features/split-portion.md) when the page shows
    /// them, their amounts scaled by <paramref name="factor"/>.
    /// </summary>
    public static string RecipeShare(this Texts t, RecipeDetail recipe, string audience, bool legacy = false,
        Func<RecipeIngredientDto, string>? line = null, AdaptedRecipe? adapted = null, BookReference? book = null,
        IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit>? splits = null, double factor = 1.0)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);

        List<string> lines = [recipe.Title, t["Recipe.Share.Verdict", t.Label(recipe.Verdict), audience]];
        if (legacy)
        {
            lines.Add(t["Recipe.Legacy"]);
        }

        if (recipe.TotalTimeMinutes is { } total)
        {
            lines.Add(t["Recipe.Share.Time", t.Minutes(total)]);
        }

        // Same all-or-nothing matching as the page. Every flag that marks no line (all of them
        // when matching fails, or a second flag with the same name) follows in its own block,
        // so nothing problematic drops out unseen. A portion taken out always shows at its line.
        line ??= ing => ing.RawText;
        var marks = splits is null ? IngredientMarks.Match(recipe.Ingredients, recipe.Flags) : SplitLines.Marks(recipe, splits);
        if (recipe.Ingredients.Count > 0)
        {
            lines.AddRange(["", t["Recipe.Ingredients"]]);
            lines.AddRange(recipe.Ingredients.Select((ing, i) => "- " + IngredientLine(i, ing)));
        }

        string IngredientLine(int i, RecipeIngredientDto ing)
        {
            var portion = marks[i] is { } flag && splits?.GetValueOrDefault(flag) is { } split
                ? SplitLines.ShareText(t, ing, flag, split, factor)
                : null;
            return portion ?? (adapted?.LineAt(i) is { } swapped ? t.AdaptedLine(swapped) : line(ing) + Action(t, marks[i]));
        }

        var unmatched = recipe.Flags.Where(f => !marks.Any(m => ReferenceEquals(m, f))).ToList();
        if (unmatched.Count > 0)
        {
            lines.AddRange(["", t["Recipe.Share.Note"]]);
            lines.AddRange(unmatched.Select(f => "- " + f.DisplayName + Action(t, f)));
        }

        if (book is not null)
        {
            lines.AddRange(["", book.Display(t) + ". " + t["Book.StepsInBook"]]);
        }
        else if (recipe.Instructions.Count > 0)
        {
            lines.AddRange(["", t["Recipe.Steps"]]);
            lines.AddRange(recipe.Instructions.Select((step, i) =>
                $"{i + 1}. {(adapted is not null && i < adapted.Steps.Count ? t.AdaptedStep(adapted.Steps[i]) : step)}"));
        }

        if (Uri.TryCreate(recipe.SourceUrl, UriKind.Absolute, out var source) && source.Scheme is "http" or "https")
        {
            // Validated, but written as stored: AbsoluteUri would percent-encode umlauts.
            lines.AddRange(["", t["Recipe.Share.Source", recipe.SourceUrl]]);
        }

        lines.AddRange(["", t["Recipe.Share.Disclaimer"]]);
        return string.Join('\n', lines);
    }

    /// <summary>
    /// " → Laktosefreier Rahm" for a real substitute (with its caveat in brackets, as on the
    /// page), otherwise " (Weglassen)" and the like.
    /// </summary>
    private static string Action(Texts t, FlaggedIngredientDto? flag) => flag switch
    {
        null => "",
        { SuggestedSubstitution: { } sub } when FlagText.HasSwap(flag) =>
            " → " + t.ShortAction(flag) + (t.SwapDetail(sub) is { } detail ? $" ({detail})" : ""),
        _ => $" ({t.ShortAction(flag)})",
    };
}
