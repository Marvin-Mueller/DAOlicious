using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Tolerable alternatives" on a yellow or red recipe: up to three green recipes of the same
/// category for the chosen party, so red is not a dead end. A plain comparison over the list
/// that was already evaluated for the party (precomputed flags, <see cref="VerdictRule"/>), no
/// scoring and no network.
/// </summary>
public static class RecipeAlternatives
{
    /// <summary>Most alternatives shown.</summary>
    public const int MaxCount = 3;

    /// <summary>true when the recipe page offers alternatives: only on yellow and red.</summary>
    public static bool Offered(Verdict verdict) => verdict is Verdict.Yellow or Verdict.Red;

    /// <summary>
    /// Picks the alternatives for <paramref name="recipeId"/> with the categories
    /// <paramref name="tags"/> from <paramref name="evaluated"/> (green for the party).
    /// Left out: the recipe itself, deleted ones, ones someone at the table answered
    /// "not tolerated", ones without a shared category, and, when the party needs the full
    /// flags (<paramref name="needsFullFlags"/>), rows rated before those were stored: their
    /// green may only hold for the default profile. Order: nobody at the table
    /// dislikes anything in it, then most shared categories, favourites, title A to Z.
    /// </summary>
    public static IReadOnlyList<RecipeListItem> Pick(
        string recipeId,
        IReadOnlyList<string> tags,
        IEnumerable<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PersonProfile>? people,
        bool needsFullFlags = false,
        int max = MaxCount)
    {
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentNullException.ThrowIfNull(evaluated);
        ArgumentNullException.ThrowIfNull(extras);
        if (tags.Count == 0 || max <= 0)
        {
            return [];
        }

        var table = people?.Select(p => p.Id).ToHashSet(StringComparer.Ordinal) ?? [];
        return [.. evaluated
            .Where(r => r.Verdict == Verdict.Green
                && !string.Equals(r.Id, recipeId, StringComparison.Ordinal)
                && !(needsFullFlags && r.HasLegacyFlags))
            .Select(r => (Recipe: r, Extras: extras.GetValueOrDefault(r.Id)))
            .Where(c => c.Extras?.DeletedAt is null && !NotTolerated(c.Extras, table))
            .Select(c => (c.Recipe, c.Extras, Shared: Shared(tags, RecipeTags.Effective(c.Recipe.Tags, c.Extras))))
            .Where(c => c.Shared > 0)
            .OrderBy(c => RecipeListView.Tastes(c.Recipe, people).Count > 0)
            .ThenByDescending(c => c.Shared)
            .ThenByDescending(c => c.Extras?.Favorite == true)
            .ThenBy(c => c.Recipe.Title, StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(c => c.Recipe.Id, StringComparer.Ordinal)
            .Take(max)
            .Select(c => c.Recipe)];
    }

    private static int Shared(IReadOnlyList<string> tags, IReadOnlyList<string> other) =>
        other.Count(t => RecipeTags.Has(tags, t));

    private static bool NotTolerated(RecipeExtras? extras, HashSet<string> table) =>
        extras?.Tried is { Count: > 0 } tried && tried.Any(t => !t.Tolerated && table.Contains(t.PersonId));
}
