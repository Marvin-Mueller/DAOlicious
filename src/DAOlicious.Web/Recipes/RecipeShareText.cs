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
    /// <summary>Builds the share text; <paramref name="audience"/> is the rendered party label.</summary>
    public static string RecipeShare(this Texts t, RecipeDetail recipe, string audience)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);

        List<string> lines = [recipe.Title, t["Recipe.Share.Verdict", t.Label(recipe.Verdict), audience]];
        if (recipe.TotalTimeMinutes is { } total)
        {
            lines.Add(t["Recipe.Share.Time", t.Minutes(total)]);
        }

        // Same all-or-nothing matching as the page: if a flag finds no line, none is marked
        // and every flag follows in its own block, so nothing problematic drops out unseen.
        var marks = IngredientMarks.Match(recipe.Ingredients, recipe.Flags);
        if (recipe.Ingredients.Count > 0)
        {
            lines.AddRange(["", t["Recipe.Ingredients"]]);
            lines.AddRange(recipe.Ingredients.Zip(marks, (ing, flag) => "- " + ing.RawText + Action(t, flag)));
        }

        if (recipe.Flags.Count > 0 && marks.All(m => m is null))
        {
            lines.AddRange(["", t["Recipe.Share.Note"]]);
            lines.AddRange(recipe.Flags.Select(f => "- " + f.DisplayName + Action(t, f)));
        }

        if (recipe.Instructions.Count > 0)
        {
            lines.AddRange(["", t["Recipe.Steps"]]);
            lines.AddRange(recipe.Instructions.Select((step, i) => $"{i + 1}. {step}"));
        }

        if (Uri.TryCreate(recipe.SourceUrl, UriKind.Absolute, out var source) && source.Scheme is "http" or "https")
        {
            lines.AddRange(["", t["Recipe.Share.Source", source.AbsoluteUri]]);
        }

        return string.Join('\n', lines);
    }

    /// <summary>" → Laktosefreier Rahm" for a real substitute, otherwise " (Weglassen)" and the like.</summary>
    private static string Action(Texts t, FlaggedIngredientDto? flag) => flag switch
    {
        null => "",
        _ when FlagText.HasSwap(flag) => " → " + t.ShortAction(flag),
        _ => $" ({t.ShortAction(flag)})",
    };
}
