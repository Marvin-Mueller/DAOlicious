using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "What didn't agree with you?" on the person page: the ingredients that keep coming back in
/// the recipes this person answered "No" for (<see cref="CommonCauses"/>). Only stored answers
/// and stored flags, compared with the profile; no knowledge base, no scoring.
/// </summary>
public static class TriedCommonCauses
{
    /// <summary>
    /// Common causes for one person: every recipe that is not deleted, still exists and whose
    /// latest answer of this person is "not tolerated", rated for this person alone.
    /// </summary>
    /// <param name="person">The person.</param>
    /// <param name="extras">All stored extras (answers per recipe).</param>
    /// <param name="recipe">Looks up a stored recipe by id; null when it is gone.</param>
    public static IReadOnlyList<CommonCause> For(
        PersonProfile person, IReadOnlyDictionary<string, RecipeExtras> extras, Func<string, RecipeDetail?> recipe)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(recipe);
        var untolerated = extras.Values
            .Where(e => e.DeletedAt is null
                && e.Tried?.Any(t => t is { Tolerated: false } && string.Equals(t.PersonId, person.Id, StringComparison.Ordinal)) == true)
            .OrderBy(e => e.RecipeId, StringComparer.Ordinal)
            .Select(e => recipe(e.RecipeId))
            .OfType<RecipeDetail>()
            .Select(r => ((IReadOnlyList<FlaggedIngredient>)[.. r.Flags.Select(RecipeEvaluation.ToDomain)],
                r.EvaluatedFor([person.Settings]).Verdict));
        return CommonCauses.For(untolerated, person.Settings);
    }
}
