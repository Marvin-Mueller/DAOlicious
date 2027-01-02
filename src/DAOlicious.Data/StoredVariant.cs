using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>An ingredient line of a written variant and the base line it stands for.</summary>
/// <param name="Line">The line as written in the variant, rated by the ingest.</param>
/// <param name="Replaces">Index of the base line it stands for; -1 = a new helper ingredient.</param>
public sealed record VariantLine(RecipeIngredientDto Line, int Replaces)
{
    /// <summary>True for a helper ingredient the variant adds ("1 TL Maisstärke · neu").</summary>
    public bool IsNew => Replaces < 0;
}

/// <summary>One listed change of a written variant, with its reason for the household.</summary>
/// <param name="Kind"><c>ingredient</c>, <c>new_ingredient</c>, <c>step</c> or <c>time</c>; an own version
/// also lists <c>removed_ingredient</c> and <c>removed_step</c>.</param>
/// <param name="Where">Ingredient index (ingredient kinds), step index (<c>step</c>) or -1 (<c>time</c>); for the
/// removed kinds the index in the original.</param>
/// <param name="Reason">One sentence a home cook understands, written at ingest; <c>own</c> for an own
/// version's changes (the household's edit, worded by the app).</param>
public sealed record VariantChange(string Kind, int Where, string Reason);

/// <summary>
/// A variant of a recipe written once at ingest (ADR 0034), as stored in
/// <c>recipe_variants</c>, keyed by the swaps it resolves: its own lines, steps, times and flags, rated like any recipe,
/// plus every change with its reason. The runtime only reads it and evaluates its flags for a
/// party with the same <see cref="RecipeEvaluation"/> as the original; it never writes one.
/// A household's own version (docs/features/our-version.md) is a row of the same table
/// with <see cref="Base"/> <c>own:&lt;household&gt;</c> and an empty <see cref="SwapKey"/>; it may
/// carry its own <see cref="Title"/>, <see cref="Servings"/> and <see cref="Nutrition"/>.
/// </summary>
public sealed record StoredVariant(
    string Base,
    string SwapKey,
    Verdict Verdict,
    IReadOnlyList<VariantLine> Ingredients,
    IReadOnlyList<FlaggedIngredientDto> Flags,
    IReadOnlyList<string> Instructions,
    IReadOnlyList<VariantChange> Changes,
    int? PrepTimeMinutes,
    int? CookTimeMinutes,
    int? RestTimeMinutes,
    int? TotalTimeMinutes,
    bool HasLegacyFlags,
    string SourceHash,
    string WrittenAt,
    string? Title = null,
    int? Servings = null,
    StoredNutrition? Nutrition = null,
    RecipeScores? Scores = null)
{
    /// <summary>Base of variants written on top of the recipe's own text.</summary>
    public const string OriginalBase = "original";

    /// <summary>Prefix of an own version's base: <c>own:&lt;household&gt;</c>.</summary>
    public const string OwnPrefix = "own:";

    /// <summary>The base of <paramref name="household"/>'s own version (<c>own_base</c> in <c>variant_store.py</c>).</summary>
    public static string OwnBase(string household) => OwnPrefix + household;

    /// <summary>True for a household's own version itself (not an adapted text on top of it).</summary>
    public bool IsOwnVersion => Base.StartsWith(OwnPrefix, StringComparison.Ordinal) && SwapKey.Length == 0;

    /// <summary>Key of the household's review answer in recipe extras: <c>base|swaps</c>.</summary>
    public string Key => Base + "|" + SwapKey;

    /// <summary>
    /// What a variant resolves, in the stored format (column <c>concerns</c>, ADR 0034 addendum):
    /// <c>line=substitute</c> per swap, by line, joined with <c>|</c>; same as
    /// <c>swaps_key</c> in <c>write_variant.py</c>.
    /// </summary>
    public static string SwapKeyOf(IEnumerable<(int Line, string Substitute)> swaps) =>
        string.Join('|', swaps.OrderBy(s => s.Line).Select(s => $"{s.Line.ToString(System.Globalization.CultureInfo.InvariantCulture)}={s.Substitute.Trim()}"));

    /// <summary>
    /// The variant as a recipe detail on top of its base (id, title, image, origin and
    /// portions stay the base's), ready for the same evaluation and pages as the original.
    /// Pass the German, unevaluated original: variant texts are German (translations follow
    /// ADR 0008 step 2), and per-person state of the original (tolerated and small-amount
    /// flags) is dropped, because it belongs to the original's lines. Verdict and
    /// <see cref="RecipeDetail.HasUnfixableCore"/> are the stored ones, valid for the default
    /// settings only; evaluate the result for a party (<see cref="RecipeEvaluation"/>).
    /// </summary>
    public RecipeDetail On(RecipeDetail original)
    {
        ArgumentNullException.ThrowIfNull(original);
        return original with
        {
            Title = Title ?? original.Title,
            Servings = Servings ?? original.Servings,
            // An own version's values once the ingest computed them; until then, and for
            // adapted texts, the original's.
            Nutrition = Nutrition ?? original.Nutrition,
            // Scores index the flags they were computed with, so the original's never fit.
            Scores = Scores,
            Verdict = Verdict,
            HasUnfixableCore = Verdict == Verdict.Red,
            Ingredients = [.. Ingredients.Select(l => l.Line)],
            Flags = Flags,
            Instructions = Instructions,
            PrepTimeMinutes = PrepTimeMinutes,
            CookTimeMinutes = CookTimeMinutes,
            RestTimeMinutes = RestTimeMinutes,
            TotalTimeMinutes = TotalTimeMinutes,
            HasLegacyFlags = HasLegacyFlags,
            IsTranslated = false,
            ToleratedFlags = null,
            SmallAmountFlags = null,
            CookedFlags = null,
            // Line masks are keyed by the base recipe's line indices (ADR 0039); a variant's
            // lines may be inserted or reordered, so it shows no season until it has its own.
            Season = null,
            Finds = null,
            // Step tags (docs/features/kids.md point 5) belong to the base's steps, not the variant's own.
            StepTags = null,
        };
    }
}
