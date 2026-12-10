using DAOlicious.Data;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The adapted view (ADR 0034) as the text of an edit form, so a household can keep what it
/// cooked as our version (docs/features/our-version.md point 10): in a line the substitute simply
/// takes the original's place, in a step it does too, followed by the step note the cooking mode
/// showed ("(Menge × 0,5)"), because an amount written in the step stays the original's.
/// Presentation only: derived from the stored flags, no knowledge base, no rating.
/// </summary>
public static class AdaptedDraftText
{
    /// <summary>The recipe's ingredient lines with the changed ones adapted, one per entry.</summary>
    public static IReadOnlyList<string> Lines(RecipeDetail recipe, AdaptedRecipe adapted)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(adapted);
        return [.. recipe.Ingredients.Select((ing, i) => adapted.LineAt(i) is { } line
            ? string.Concat(line.Segments.Select(s => s.Substitute ?? s.Text))
            : ing.RawText)];
    }

    /// <summary>Every step with the substitutes in place of the originals they name.</summary>
    public static IReadOnlyList<string> Steps(Texts t, AdaptedRecipe adapted)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(adapted);
        return [.. adapted.Steps.Select(segments => string.Concat(segments.Select(s => s.Substitute is not { } sub
            ? s.Text
            : sub + (t.StepNote(s) is { } note ? " " + note : ""))))];
    }
}
