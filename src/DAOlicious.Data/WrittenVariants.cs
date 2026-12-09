using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Which written variant (ADR 0034, wish 15c) belongs to a party's adapted view: the one whose
/// swaps are exactly the substitutes the evaluation picked for that party, and that is not Red
/// for it. Pure: the caller evaluates (<see cref="RecipeEvaluation"/>), nothing is looked up.
/// </summary>
public static class WrittenVariants
{
    /// <summary>
    /// The swaps of an adapted view in the stored key format (<see cref="StoredVariant.SwapKeyOf"/>):
    /// each changed line's index with the substitute it names. Empty when nothing is swapped.
    /// </summary>
    public static string SwapKeyOf(AdaptedRecipe adapted)
    {
        ArgumentNullException.ThrowIfNull(adapted);
        return StoredVariant.SwapKeyOf(adapted.Lines
            .Select(l => (l.Index, l.Segments.FirstOrDefault(s => s.Substitute is not null)?.Substitute))
            .Where(s => s.Substitute is not null)
            .Select(s => (s.Index, s.Substitute!)));
    }

    /// <summary>
    /// The base text the party's adapted view stands on: the household's own version when the
    /// page shows it (<paramref name="shown"/> carries <see cref="RecipeDetail.Own"/>, wish 43b),
    /// otherwise the original. <paramref name="variants"/> are the household's rows, so its own
    /// version's base names that household.
    /// </summary>
    public static string BaseOf(RecipeDetail shown, IEnumerable<StoredVariant> variants)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(variants);
        return shown.Own is not null && variants.FirstOrDefault(v => v.IsOwnVersion) is { } own
            ? own.Base
            : StoredVariant.OriginalBase;
    }

    /// <summary>
    /// The variant for the party's adapted view, or null: written on the same base text
    /// (<paramref name="onBase"/>: <c>original</c>, or the household's own version, wish 43b), same
    /// swap key, and its own flags (evaluated for the party by <paramref name="verdictFor"/>) are
    /// Green or Yellow. The swap key's line numbers belong to that base, so a row on another base
    /// never fits, even with the same key.
    /// </summary>
    public static StoredVariant? Pick(
        IEnumerable<StoredVariant> variants, AdaptedRecipe adapted, Func<StoredVariant, Verdict> verdictFor, string onBase = StoredVariant.OriginalBase)
    {
        ArgumentNullException.ThrowIfNull(variants);
        ArgumentNullException.ThrowIfNull(verdictFor);
        var key = SwapKeyOf(adapted);
        return key.Length == 0
            ? null
            : variants.FirstOrDefault(v =>
                string.Equals(v.Base, onBase, StringComparison.Ordinal)
                && string.Equals(v.SwapKey, key, StringComparison.Ordinal)
                && verdictFor(v) != Verdict.Red);
    }

    /// <summary>
    /// Whether the household still has to review the variant once before it shows: no answer
    /// stored under its <see cref="StoredVariant.Key"/> yet.
    /// </summary>
    public static bool NeedsReview(StoredVariant variant, IReadOnlyDictionary<string, bool>? answers)
    {
        ArgumentNullException.ThrowIfNull(variant);
        return answers?.ContainsKey(variant.Key) != true;
    }

    /// <summary>Whether the household accepted the variant, so it replaces the derived adapted view.</summary>
    public static bool IsAccepted(StoredVariant variant, IReadOnlyDictionary<string, bool>? answers)
    {
        ArgumentNullException.ThrowIfNull(variant);
        return answers is not null && answers.TryGetValue(variant.Key, out var accepted) && accepted;
    }
}
