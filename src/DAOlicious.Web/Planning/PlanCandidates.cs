using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// The recipe list a suggestion picks from ("Fill the week", the vote on tonight's dish):
/// every recipe evaluated for the party from stored flags (ADR 0001), deleted ones left out,
/// plus the planned recipes around the days that the list hides (red for this party), so
/// their main ingredients still count for variety.
/// </summary>
internal static class PlanCandidates
{
    /// <summary>Evaluated list and the planned recipes outside it between <paramref name="from"/> and <paramref name="to"/>.</summary>
    public static (IReadOnlyList<RecipeListItem> Evaluated, IReadOnlyList<RecipeListItem> Planned) For(
        IRecipeQuery recipes,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<IntoleranceSettings> party,
        ContentLanguage language,
        IReadOnlyList<PlannedMeal> meals,
        DateOnly from,
        DateOnly to)
    {
        var filter = new RecipeFilter(Audience: party, Language: language);
        IReadOnlyList<RecipeListItem> evaluated = [.. recipes.Query(filter)
            .Where(r => !(extras.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))];

        var known = evaluated.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var missing = meals
            .Where(m => m.Day >= from && m.Day <= to && !known.Contains(m.RecipeId))
            .Select(m => m.RecipeId)
            .ToHashSet(StringComparer.Ordinal);
        IReadOnlyList<RecipeListItem> planned = missing.Count == 0
            ? []
            : [.. recipes.Query(filter with { HideRed = false }).Where(r => missing.Contains(r.Id))];
        return (evaluated, planned);
    }
}
