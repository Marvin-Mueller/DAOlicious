namespace DAOlicious.Domain;

/// <summary>
/// Transparency anchor for the UI ("why yellow?").
/// Contains the full justification per flagged ingredient.
/// </summary>
public sealed record FlaggedIngredient(
    string DisplayName,
    StructuralRole Role,
    ToleranceClass HistamineClass,
    HistamineMechanisms Mechanisms,
    bool FreshnessDependent,
    LactoseLoad Lactose,
    Substitution? SuggestedSubstitution,
    FoodTraits Contains = FoodTraits.None,
    FoodTraits MayContain = FoodTraits.None,
    /// <summary>
    /// All substitution candidates in order of preference (ingest). The runtime picks the
    /// first one that is unproblematic for everyone and stores it in <see cref="SuggestedSubstitution"/>.
    /// Empty = only <see cref="SuggestedSubstitution"/> is known (legacy rows, tests).
    /// </summary>
    IReadOnlyList<Substitution>? Alternatives = null,
    /// <summary>Canonical name of the recipe line this flag belongs to (links flag and ingredient line).</summary>
    string? CanonicalName = null,
    /// <summary>
    /// Amount class per serving for each dose-sensitive trait of the line (ADR 0028, ingest);
    /// null = none decided (older rows, traits without a threshold): everything counts.
    /// </summary>
    IReadOnlyDictionary<FoodTraits, DoseClass>? Doses = null,
    /// <summary>
    /// Grams of the food per serving (ingest, docs/features/personal-thresholds.md rule 5); null = cannot be known (no
    /// amount, servings or unit conversion, older rows). Compared with a person's "tolerated up
    /// to" amount at runtime; an unknown amount never counts as small.
    /// </summary>
    decimal? Grams = null,
    /// <summary>
    /// Which rating lists do not know this line (ADR 0070, flags_version 7). A flag with a gap and
    /// an empty load is a pure gap flag: problematic for nobody by the lists.
    /// </summary>
    KnowledgeGap Gap = KnowledgeGap.None,
    /// <summary>
    /// Raw or heated on the plate (ADR 0071, flags_version 8); only decided for a line with a
    /// pollen trait. Unknown counts as raw.
    /// </summary>
    HeatState Heat = HeatState.Unknown,
    /// <summary>Pollen kinds of this line whose cross-reaction cooking removes (ADR 0071); the rest is heat stable.</summary>
    FoodTraits HeatLabile = FoodTraits.None,
    /// <summary>
    /// Id of the household's homemade recipe this flag was carried from (ADR 0073, flags_version 9);
    /// null for a flag of the recipe's own line. Rating ignores it; the "Why?" text names the place.
    /// </summary>
    string? Via = null)
{
    /// <summary>The intrinsic load of the flagged ingredient.</summary>
    public IngredientLoad Load => new(HistamineClass, FreshnessDependent, Lactose, Contains, MayContain);

    /// <summary>Traits this line brings only in a small amount per serving.</summary>
    public FoodTraits SmallDose => (Doses ?? new Dictionary<FoodTraits, DoseClass>())
        .Where(d => d.Value == DoseClass.Small)
        .Aggregate(FoodTraits.None, (all, d) => all | d.Key);

    /// <summary>Pollen kinds cooking took away on this line: heat labile and heated by every step.</summary>
    public FoodTraits CookedAway => Heat == HeatState.Heated ? HeatLabile : FoodTraits.None;

    /// <summary>Candidates for the runtime choice; falls back to the single suggestion.</summary>
    public IReadOnlyList<Substitution> Candidates =>
        Alternatives is { Count: > 0 } all ? all : Single(SuggestedSubstitution);

    private static IReadOnlyList<Substitution> Single(Substitution? substitution) =>
        substitution is null ? [] : [substitution];
}
