namespace DAOlicious.Domain;

/// <summary>
/// An ingredient that was in several recipes a person did not tolerate.
/// </summary>
/// <param name="CanonicalName">Canonical name stored at import: the word saved in the profile.</param>
/// <param name="DisplayName">Name as shown on the recipe page (first recipe that had it).</param>
/// <param name="Count">In how many of the counted recipes it was.</param>
/// <param name="Of">How many "not tolerated" recipes were counted.</param>
public sealed record CommonCause(string CanonicalName, string DisplayName, int Count, int Of);

/// <summary>
/// "What didn't agree with you?" (idea from #79): counts the likely causes
/// (<see cref="ToleranceSuspects.Candidates"/>) across all recipes a person answered "No" for,
/// and points out those that keep coming back. Pure: only the stored flags and the profile.
/// </summary>
public static class CommonCauses
{
    /// <summary>An ingredient must be in at least this many "No" recipes to be pointed out.</summary>
    public const int MinCount = 2;

    /// <summary>At most this many causes are pointed out.</summary>
    public const int Max = 3;

    /// <summary>
    /// The causes that were in at least <see cref="MinCount"/> of the counted recipes, most
    /// frequent first (ties: the order they first appeared in), at most <see cref="Max"/>.
    /// Red recipes are not counted (the reason is known), and nothing already on the person's
    /// "does not tolerate" list is offered.
    /// </summary>
    /// <param name="untolerated">Flags and the verdict for this person of every recipe they did not tolerate.</param>
    /// <param name="settings">The person's settings.</param>
    public static IReadOnlyList<CommonCause> For(
        IEnumerable<(IReadOnlyList<FlaggedIngredient> Flags, Verdict Verdict)> untolerated, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(untolerated);
        ArgumentNullException.ThrowIfNull(settings);
        var counts = new Dictionary<string, (ToleranceSuspect First, int Count, int Order)>(StringComparer.OrdinalIgnoreCase);
        var of = 0;
        foreach (var (flags, verdict) in untolerated)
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

        return [.. counts.Values
            .Where(c => c.Count >= MinCount)
            .OrderByDescending(c => c.Count)
            .ThenBy(c => c.Order)
            .Take(Max)
            .Select(c => new CommonCause(c.First.CanonicalName, c.First.DisplayName, c.Count, of))];
    }
}
