namespace DAOlicious.Domain;

/// <summary>An ingredient of a recipe someone did not tolerate that may have been the cause.</summary>
/// <param name="CanonicalName">Canonical name stored at import: the word saved in the profile.</param>
/// <param name="DisplayName">Name as shown on the recipe page.</param>
public sealed record ToleranceSuspect(string CanonicalName, string DisplayName);

/// <summary>
/// Learning from "not tolerated" (idea from #25): when a person did not tolerate a green or
/// yellow recipe, the ingredients with a histamine or lactose load that ingest flagged are the
/// likely causes, also those the list calls fine for this person. Pure, only reads the stored
/// flags and the profile (no knowledge base, no scoring).
/// </summary>
public static class ToleranceSuspects
{
    /// <summary>At most this many suspects are offered.</summary>
    public const int Max = 6;

    /// <summary>
    /// Suspects for one person: flags with a histamine or lactose load, in recipe order, once
    /// per canonical name, without those the person already does not tolerate. Empty for a red
    /// verdict (the reason is known already) and when nothing is left.
    /// </summary>
    /// <param name="flags">All flags stored for the recipe (not filtered for a party).</param>
    /// <param name="settings">The person's settings.</param>
    /// <param name="verdict">The recipe's verdict for this person.</param>
    public static IReadOnlyList<ToleranceSuspect> For(
        IEnumerable<FlaggedIngredient>? flags, IntoleranceSettings settings, Verdict verdict) =>
        [.. Candidates(flags, settings, verdict).Take(Max)];

    /// <summary>
    /// All suspects of <see cref="For"/> without the cap: flags with a load, in recipe order, once
    /// per canonical name, without those already noted; none for a red verdict.
    /// </summary>
    public static IEnumerable<ToleranceSuspect> Candidates(
        IEnumerable<FlaggedIngredient>? flags, IntoleranceSettings settings, Verdict verdict)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return verdict == Verdict.Red || flags is null ? [] : Loaded(flags, settings);
    }

    private static IEnumerable<ToleranceSuspect> Loaded(IEnumerable<FlaggedIngredient> flags, IntoleranceSettings settings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var flag in flags)
        {
            if (flag.CanonicalName is not { Length: > 0 } name
                || !HasLoad(flag)
                || settings.DoesNotTolerate(name)
                || !seen.Add(name))
            {
                continue;
            }

            yield return new(name, string.IsNullOrWhiteSpace(flag.DisplayName) ? name : flag.DisplayName);
        }
    }

    /// <summary>
    /// Adds the chosen words to the person's "does not tolerate" list (kept in order, no
    /// duplicates, capped like dislikes by <see cref="TasteRule.Clean(IEnumerable{string})"/>).
    /// A word on the "tolerates" list is taken off there: the new experience wins.
    /// </summary>
    public static IntoleranceSettings Note(IntoleranceSettings settings, IEnumerable<string?> words)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var added = TasteRule.Clean(words.Where(w => !string.IsNullOrWhiteSpace(w)).Select(w => w!));
        if (added.Count == 0)
        {
            return settings;
        }

        var notTolerated = TasteRule.Clean([.. settings.NotTolerated ?? [], .. added]);
        var tolerated = (settings.Tolerated ?? [])
            .Where(t => !added.Any(a => string.Equals(a, t, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var noted = settings with
        {
            NotTolerated = notTolerated.Count == 0 ? null : notTolerated,
            Tolerated = tolerated.Count == 0 ? null : tolerated,
        };
        return ToleratedAmounts.Keep(noted, settings.ToleratedUpTo);
    }

    private static bool HasLoad(FlaggedIngredient flag) =>
        flag.HistamineClass != ToleranceClass.WellTolerated
        || flag.FreshnessDependent
        || flag.Mechanisms != HistamineMechanisms.None
        || flag.Lactose != LactoseLoad.None;
}
