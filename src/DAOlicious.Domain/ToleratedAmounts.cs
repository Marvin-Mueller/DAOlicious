namespace DAOlicious.Domain;

/// <summary>
/// Writes the person's "tolerated up to" amounts (docs/features/personal-thresholds.md rule 3): an amount always belongs to
/// a word on <see cref="IntoleranceSettings.Tolerated"/>. Pure.
/// </summary>
public static class ToleratedAmounts
{
    /// <summary>Largest amount per serving a person can store (grams).</summary>
    public const int MaxGrams = 5000;

    /// <summary>
    /// Adds the word to the "tolerates" list with an amount (a "Yes" to an ingredient offer),
    /// in place of what the list said about that food (<see cref="WithoutFood"/>). A
    /// word the person does not tolerate stays untouched: the experience that did not go well wins.
    /// </summary>
    public static IntoleranceSettings Add(IntoleranceSettings settings, string word, int grams)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(word);
        var clean = TasteRule.Clean([word]);
        if (clean.Count == 0 || grams is < 1 or > MaxGrams || settings.DoesNotTolerate(clean[0]))
        {
            return settings;
        }

        var tolerated = TasteRule.Clean([.. WithoutFood(settings, clean[0]).Tolerated ?? [], clean[0]]);
        var amounts = Amounts(settings, tolerated);
        amounts[clean[0]] = grams;
        return Normalized(settings, tolerated, amounts);
    }

    /// <summary>Takes the word and its amount off the "tolerates" list ("Undo").</summary>
    public static IntoleranceSettings Remove(IntoleranceSettings settings, string word)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(word);
        var tolerated = Without(settings.Tolerated, word);
        return Normalized(settings, tolerated, Amounts(settings, tolerated));
    }

    /// <summary>
    /// Takes every word off the "tolerates" list that lifts this food (<see cref="TasteRule.MatchesWhole"/>),
    /// also in another spelling: a new experience of the food replaces them all.
    /// </summary>
    internal static IntoleranceSettings WithoutFood(IntoleranceSettings settings, string food)
    {
        List<string> tolerated = [.. (settings.Tolerated ?? []).Where(t => !TasteRule.MatchesWhole(t, food) && !SameEntry(t, food))];
        return Normalized(settings, tolerated, Amounts(settings, tolerated));
    }

    /// <summary>Puts a word back exactly as it was, next to other spellings of the food.</summary>
    internal static IntoleranceSettings Restore(IntoleranceSettings settings, string word, int? grams)
    {
        var tolerated = TasteRule.Clean([.. Without(settings.Tolerated, word), word]);
        var amounts = Amounts(settings, Without(tolerated, word));
        if (grams is { } limit)
        {
            amounts[word.Trim()] = limit;
        }

        return Normalized(settings, tolerated, amounts);
    }

    /// <summary>
    /// The settings with only amounts that belong to a word still on the list (after the
    /// person page or "Avoid any of these?" changed the words).
    /// </summary>
    public static IntoleranceSettings Keep(IntoleranceSettings settings, IReadOnlyDictionary<string, int>? amounts)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var tolerated = settings.Tolerated ?? [];
        var kept = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (word, grams) in amounts ?? new Dictionary<string, int>())
        {
            if (grams is >= 1 and <= MaxGrams && tolerated.FirstOrDefault(t => string.Equals(t, word, StringComparison.OrdinalIgnoreCase)) is { } listed)
            {
                kept[listed] = grams;
            }
        }

        return Normalized(settings, tolerated, kept);
    }

    private static List<string> Without(IReadOnlyList<string>? words, string word) =>
        [.. (words ?? []).Where(t => !SameEntry(t, word))];

    private static bool SameEntry(string entry, string word) =>
        string.Equals(entry, word.Trim(), StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, int> Amounts(IntoleranceSettings settings, IReadOnlyList<string> tolerated) =>
        (settings.ToleratedUpTo ?? new Dictionary<string, int>())
            .Where(e => tolerated.Any(t => string.Equals(t, e.Key, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase);

    private static IntoleranceSettings Normalized(IntoleranceSettings settings, IReadOnlyList<string> tolerated, Dictionary<string, int> amounts) =>
        settings with
        {
            Tolerated = tolerated.Count == 0 ? null : tolerated,
            ToleratedUpTo = amounts.Count == 0 ? null : new SortedDictionary<string, int>(amounts, StringComparer.Ordinal),
        };
}
