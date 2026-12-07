using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "What didn't agree with you?" on the person page: the ingredients that keep coming back in
/// the recipes this person answered "No" for, weighed against the ones they answered "Yes"
/// for (<see cref="CommonCauses"/>). Only stored answers
/// and stored flags, compared with the profile; no knowledge base, no scoring.
/// </summary>
public static class TriedCommonCauses
{
    /// <summary>
    /// Common causes for one person: every recipe that is not deleted and still exists, with a
    /// "not tolerated" answer of this person (or only "tolerated" answers, which weigh against
    /// an ingredient), rated for this person alone.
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
        // A recipe counts as tolerated only when this person never answered "No" for it.
        var answered = extras.Values
            .Where(e => e.DeletedAt is null)
            .Select(e => (e.RecipeId, Answers: e.Tried?.Where(t => string.Equals(t.PersonId, person.Id, StringComparison.Ordinal)).ToList() ?? []))
            .Where(e => e.Answers.Count > 0)
            .OrderBy(e => e.RecipeId, StringComparer.Ordinal)
            .ToList();
        return CommonCauses.For(
            Rated(answered.Where(e => e.Answers.Any(t => !t.Tolerated))),
            person.Settings,
            Rated(answered.Where(e => e.Answers.All(t => t.Tolerated))));

        IEnumerable<(IReadOnlyList<FlaggedIngredient>, Verdict)> Rated(IEnumerable<(string RecipeId, List<TriedEntry> Answers)> recipes)
        {
            return recipes
                .Select(e => recipe(e.RecipeId))
                .OfType<RecipeDetail>()
                .Select(r => ((IReadOnlyList<FlaggedIngredient>)[.. r.Flags.Select(RecipeEvaluation.ToDomain)],
                    r.EvaluatedFor([person.Settings]).Verdict));
        }
    }
}
