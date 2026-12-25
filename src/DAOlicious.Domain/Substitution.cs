namespace DAOlicious.Domain;

public sealed record Substitution(
    string FromCanonical,
    string ToDisplay,
    CookingContext Context,
    SubstitutionQuality Quality,
    string Note)
{
    /// <summary>Ingest only: what the substitution resolves (from the knowledge base).</summary>
    public SubstitutionFixes? Fixes { get; init; }

    /// <summary>
    /// Ingest only: true = replaces the ingredient only where it is not the defining part of
    /// the dish (flaxseed binds a cake batter but cannot carry a quiche or an omelette), so the
    /// scorer drops it for a <see cref="StructuralRole.Defining"/> line.
    /// </summary>
    public bool NotWhenDefining { get; init; }

    /// <summary>
    /// Load the substitute still carries (computed during ingest, persisted).
    /// null = legacy substitution from before ADR 0007: treated as solving the problem.
    /// </summary>
    public IngredientLoad? Remaining { get; init; }

    /// <summary>
    /// true = not another ingredient but the same one in a suitable variant: the traits are
    /// product-dependent, so the label decides ("check label").
    /// </summary>
    public bool LabelCheck { get; init; }

    /// <summary>
    /// true = the same food, cooked (docs/features/pollen-food-fit.md point 6): the line's heat-labile pollen
    /// kinds (<see cref="FlaggedIngredient.HeatLabile"/>) stay in <see cref="Remaining"/> and drop out
    /// only for a person who takes them cooked (<see cref="TraitHeatRule.RemainingFor"/>). Persisted.
    /// </summary>
    public bool Cooks { get; init; }

    /// <summary>
    /// Pollen kinds of <see cref="Remaining"/> that cooking took away because the line is heated
    /// (ADR 0071): the substitute takes the heat state of its line, so apple sauce in a baked cake
    /// counts as cooked. Lifted per person like the flag's own (<see cref="TraitHeatRule.RemainingFor"/>). Persisted.
    /// </summary>
    public FoodTraits CookedAway { get; init; }

    /// <summary>
    /// What to look for when buying the substitute ("in a can, at least 15 % fat"), from the
    /// knowledge base; null = no hint. Display only, never part of the rating.
    /// </summary>
    public string? Product { get; init; }

    /// <summary>Names in other languages next to the German one, for <see cref="VerdictRule.IsRefused"/>.</summary>
    public IReadOnlyList<string> TranslatedNames { get; init; } = [];

    /// <summary>
    /// Amount of the substitute per amount of the original (0.5 = half as much); null = 1:1.
    /// From the knowledge base, persisted in the flags; the adapted recipe view (ADR 0034)
    /// scales the line with it.
    /// </summary>
    public double? Ratio { get; init; }

    /// <summary>
    /// The substitute in its own unit for originals measured in a given unit ("6 Blatt
    /// Gelatine" → "¾ TL Agar-Agar"); empty = the original's unit with <see cref="Ratio"/>.
    /// From the knowledge base, persisted in the flags.
    /// </summary>
    public IReadOnlyList<UnitSwap> Units { get; init; } = [];
}

/// <summary>
/// A substitute measured in another unit than the original: <see cref="Per"/> of the original
/// in one of the units <see cref="From"/> take <see cref="Amount"/> <see cref="Unit"/> of the
/// substitute ("6 Blatt" → "0.75 TL").
/// </summary>
public sealed record UnitSwap(IReadOnlyList<string> From, double Per, double Amount, string Unit)
{
    /// <summary>Amount of the substitute per one unit of the original.</summary>
    public double Ratio => Amount / Per;

    /// <summary>
    /// True when <paramref name="unit"/> is one of <paramref name="from"/> ("Blatt", "Blatt." and "blatt"
    /// alike); a line without a unit ("2 Eier") counts pieces and matches "Stück".
    /// </summary>
    public static bool Matches(IReadOnlyList<string> from, string? unit)
    {
        var u = unit?.Trim().TrimEnd('.');
        return from.Any(f => string.IsNullOrEmpty(u)
            ? string.Equals(f.Trim(), "Stück", StringComparison.OrdinalIgnoreCase)
            : string.Equals(f.Trim().TrimEnd('.'), u, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// What a substitution resolves (ingest only). Everything not listed stays with the
/// substitute. <see cref="SubstituteKey"/> is looked up to add the substitute's own load
/// (e.g. soy for a soy drink); null skips the lookup (same product, e.g. "check label").
/// </summary>
public sealed record SubstitutionFixes(
    bool Histamine,
    bool Lactose,
    FoodTraits Traits,
    string? SubstituteKey)
{
    /// <summary>
    /// The traits the original leaves behind: <see cref="Traits"/>, and for another food (one with
    /// a <see cref="SubstituteKey"/>) every pollen kind too. A pollen cross-reaction belongs to
    /// the food itself (ADR 0071); the substitute brings only its own, so no "fixes" list names them.
    /// </summary>
    public FoodTraits RemovedTraits =>
        string.IsNullOrWhiteSpace(SubstituteKey) ? Traits : (Traits | PollenKinds.All) & ~KeptPollen;

    /// <summary>
    /// Pollen kinds of a food that stays in the dish, because the swap changes only another part of the
    /// line: "Glutenfrei Paniertes" for "panierter Sellerie" changes the breading, not the celery. They stay
    /// even where <see cref="Traits"/> names the kind, as a nut swap does for the hazelnut's own.
    /// </summary>
    public FoodTraits KeptPollen { get; init; }

    /// <summary>
    /// The same food, cooked ("fixes": ["Cooked"], docs/features/pollen-food-fit.md point 6): it takes away the
    /// heat-labile pollen kinds of the line, but only for a person who takes them cooked, so the
    /// remaining load keeps them and the runtime lifts them per person (<see cref="TraitHeatRule.RemainingFor"/>).
    /// </summary>
    public bool Cooks { get; init; }

    /// <summary>
    /// A load the substitute has in this line on top of its own: the celery of "Gurken (mit Sellerie) oder
    /// Tomaten" when the gherkins are picked, or the little lactose of the raclette next to a swapped milk.
    /// Null when the line says nothing more of it.
    /// </summary>
    public IngredientLoad? Brings { get; init; }
}
