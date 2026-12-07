namespace DAOlicious.Domain;

/// <summary>
/// An ingredient that was in several recipes a person did not tolerate.
/// </summary>
/// <param name="CanonicalName">Canonical name stored at import: the word saved in the profile.</param>
/// <param name="DisplayName">Name as shown on the recipe page (first recipe that had it).</param>
/// <param name="Count">In how many of the counted recipes it was.</param>
/// <param name="Of">How many "not tolerated" recipes were counted.</param>
/// <param name="Tolerated">In how many of the counted tolerated ("Yes") recipes it was too.</param>
/// <param name="OfTolerated">How many tolerated recipes were counted.</param>
public sealed record CommonCause(string CanonicalName, string DisplayName, int Count, int Of, int Tolerated = 0, int OfTolerated = 0)
{
    /// <summary>
    /// How strongly it points at this ingredient: its share of the "No" recipes minus its
    /// share of the "Yes" recipes. An ingredient that is just as common in what agreed with the
    /// person is a weak suspect.
    /// </summary>
    public double Weight => Share(Count, Of) - Share(Tolerated, OfTolerated);

    private static double Share(int count, int of) => of == 0 ? 0 : (double)count / of;
}

/// <summary>
/// "What didn't agree with you?" (idea from #79): counts the likely causes
/// (<see cref="ToleranceSuspects.Candidates"/>) across all recipes a person answered "No" for,
/// and points out those that keep coming back. Recipes the person answered "Yes" for weigh
/// against an ingredient (idea from #104). Pure: only the stored flags and the profile.
/// </summary>
public static class CommonCauses
{
    /// <summary>An ingredient must be in at least this many "No" recipes to be pointed out.</summary>
    public const int MinCount = 2;

    /// <summary>At most this many causes are pointed out.</summary>
    public const int Max = 3;

    /// <summary>
    /// The causes that were in at least <see cref="MinCount"/> of the counted "No" recipes,
    /// strongest first by <see cref="CommonCause.Weight"/> (then the more frequent one, then the
    /// order they first appeared in), at most <see cref="Max"/>. Red recipes are not counted on
    /// either side (the reason is known), and nothing already on the person's "does not
    /// tolerate" list is offered.
    /// </summary>
    /// <param name="untolerated">Flags and the verdict for this person of every recipe they did not tolerate.</param>
    /// <param name="settings">The person's settings.</param>
    /// <param name="tolerated">The same for every recipe they did tolerate; null or empty = only "No" answers count.</param>
    public static IReadOnlyList<CommonCause> For(
        IEnumerable<(IReadOnlyList<FlaggedIngredient> Flags, Verdict Verdict)> untolerated,
        IntoleranceSettings settings,
        IEnumerable<(IReadOnlyList<FlaggedIngredient> Flags, Verdict Verdict)>? tolerated = null)
    {
        ArgumentNullException.ThrowIfNull(untolerated);
        ArgumentNullException.ThrowIfNull(settings);
        var (no, of) = Count(untolerated, settings);
        var (yes, ofYes) = Count(tolerated ?? [], settings);

        return [.. no
            .Where(c => c.Value.Count >= MinCount)
            .Select(c => (c.Value.Order, Cause: new CommonCause(
                c.Value.First.CanonicalName, c.Value.First.DisplayName, c.Value.Count, of,
                yes.TryGetValue(c.Key, out var y) ? y.Count : 0, ofYes)))
            .OrderByDescending(c => c.Cause.Weight)
            .ThenByDescending(c => c.Cause.Count)
            .ThenBy(c => c.Order)
            .Take(Max)
            .Select(c => c.Cause)];
    }

    /// <summary>In how many of the (not red) recipes each likely cause was, and how many recipes counted.</summary>
    private static (Dictionary<string, (ToleranceSuspect First, int Count, int Order)> Counts, int Of) Count(
        IEnumerable<(IReadOnlyList<FlaggedIngredient> Flags, Verdict Verdict)> recipes, IntoleranceSettings settings)
    {
        var counts = new Dictionary<string, (ToleranceSuspect First, int Count, int Order)>(StringComparer.OrdinalIgnoreCase);
        var of = 0;
        foreach (var (flags, verdict) in recipes)
        {
            if (verdict == Verdict.Red)
            {
                continue;
            }

            of++;
            foreach (var suspect in ToleranceSuspects.Candidates(flags, settings, verdict))
            {
                counts[suspect.CanonicalName] = counts.TryGetValue(suspect.CanonicalName, out var c)
                    ? c with { Count = c.Count + 1 }
                    : (suspect, 1, counts.Count);
            }
        }

        return (counts, of);
    }
}
