using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The recipe as the party can cook it (ADR 0034), for the web page and the native app: lines with
/// a substitute, lines to leave out, and lines whose portion is taken out for one person.
/// </summary>
/// <param name="Swaps">Substituted lines and steps; null when no substitute changes anything or Red.</param>
/// <param name="LeftOut">How many lines go without a substitute.</param>
/// <param name="LeftOutNames">Names of those lines, marked in the steps.</param>
/// <param name="Split">How many lines keep the original with a separate portion.</param>
public sealed record AdaptedView(AdaptedRecipe? Swaps, int LeftOut, IReadOnlyList<string> LeftOutNames, int Split)
{
    /// <summary>A recipe nothing is changed in.</summary>
    public static AdaptedView None { get; } = new(null, 0, [], 0);

    /// <summary>Whether there is an adapted view next to the text as written.</summary>
    public bool Changes => Swaps is not null || LeftOut > 0 || Split > 0;

    /// <summary>The view of a recipe already evaluated for <paramref name="people"/>.</summary>
    /// <param name="recipe">The evaluated recipe.</param>
    /// <param name="people">Who eats along.</param>
    /// <param name="factor">What the amounts are multiplied by.</param>
    /// <param name="guests">Guests without a profile.</param>
    public static AdaptedView For(RecipeDetail recipe, IReadOnlyList<PersonProfile> people, double factor, int guests = 0)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        // A split line stays the original for the others, so nothing replaces it or leaves it out.
        var adaptable = SplitLines.WithoutPicked(recipe, people, guests);
        return new(AdaptedRecipe.For(adaptable, factor), LeftOutLines.CountOf(adaptable), LeftOutLines.NamesOf(adaptable),
            recipe.Flags.Count - adaptable.Flags.Count);
    }
}
