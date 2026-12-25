namespace DAOlicious.Domain;

/// <summary>
/// Personal intolerance settings: which axes are active and where the person's threshold lies.
/// One instance per person (see <see cref="PersonProfile"/>); the verdict is evaluated
/// per settings at runtime via <see cref="VerdictRule"/>.
/// </summary>
public sealed record IntoleranceSettings(
    bool HistamineActive,
    bool LactoseActive,
    bool AssumeFresh,
    /// <summary>true = SIGHI "uncertain" ingredients count as problematic (strict); false = only "avoid".</summary>
    bool AvoidUncertainHistamine = true,
    /// <summary>true = also low residual lactose (hard cheese, butter) counts as problematic.</summary>
    bool AvoidLowLactose = false,
    /// <summary>Diet preset (ADR 0007); expands to avoided traits via <see cref="DietRules"/>.</summary>
    Diet Diet = Diet.Omnivore,
    /// <summary>Individually avoided traits (allergies, intolerances, pork, alcohol).</summary>
    FoodTraits Avoid = FoodTraits.None,
    /// <summary>
    /// true = cheese with animal rennet is fine despite a meat-free diet. Only counts for
    /// pescetarian and vegetarian: a vegan never eats it (see <see cref="RennetAllowed"/>).
    /// </summary>
    bool AllowAnimalRennet = false)
{
    /// <summary>
    /// Whether animal rennet is allowed after all: only for a pescetarian or vegetarian who
    /// ticked it. A switch left on from an earlier vegetarian setting does not lift the vegan block.
    /// </summary>
    public bool RennetAllowed => AllowAnimalRennet && (Diet is Diet.Pescetarian or Diet.Vegetarian);

    /// <summary>All traits this person avoids: individual choices, their families' members and the diet.</summary>
    public FoodTraits EffectiveAvoid =>
        TraitFamilies.Expand(Avoid | DietRules.Excludes(Diet)) & ~(RennetAllowed ? FoodTraits.AnimalRennet : FoodTraits.None);

    /// <summary>
    /// Ingredients the person tolerates despite the list (own threshold, tested): their
    /// histamine and lactose load no longer counts for this person. Diets and allergies still
    /// do. Words as typed, matched strictly against the whole name (<see cref="TasteRule.MatchesWhole"/>):
    /// lifting a load must never spread to related products. null = none.
    /// </summary>
    public IReadOnlyList<string>? Tolerated { get; init; }

    /// <summary>
    /// The amount part of <see cref="Tolerated"/> entries (docs/features/personal-thresholds.md rule 3): grams per serving up
    /// to which the word in <see cref="Tolerated"/> is tolerated, keyed by that word. A word
    /// without an amount is tolerated in any amount (today's meaning, words typed by hand); an
    /// amount whose word is not in <see cref="Tolerated"/> means nothing. null = none.
    /// </summary>
    public IReadOnlyDictionary<string, int>? ToleratedUpTo { get; init; }

    /// <summary>
    /// Ingredients the person does not tolerate although the list calls them fine (own
    /// experience): such a flag counts as problematic for this person, whatever its load.
    /// Matched broadly like dislikes (<see cref="TasteRule.Matches"/>), which errs on the safe
    /// side. Wins over <see cref="Tolerated"/>. null = none.
    /// </summary>
    public IReadOnlyList<string>? NotTolerated { get; init; }

    /// <summary>
    /// Avoided traits where a small amount per serving is fine for this person (ADR 0028; only
    /// <see cref="TraitDoseRule.Dosable"/> counts). A line the ingest classed as small then no
    /// longer counts for that trait; an unknown amount always does.
    /// </summary>
    public FoodTraits SmallAmountsFine { get; init; }

    /// <summary>
    /// Avoided traits where traces count too (ADR 0032 item 6, ADR 0029 item 2): a scanned product
    /// whose "may contain" list names one of them is unsuitable for this person. Only counts for
    /// traits in <see cref="EffectiveAvoid"/>; a family covers its members (nuts cover hazelnut).
    /// Recipes have no "may contain" list, so their verdict never changes.
    /// </summary>
    public FoodTraits TracesToo { get; init; }

    /// <summary>
    /// Avoided pollen traits where cooked food is fine for this person (ADR 0071; only
    /// <see cref="TraitHeatRule.HeatLabile"/> counts, the parent covers its kinds). A line the ingest
    /// found heated then no longer counts for a heat-labile kind of its food; raw or unknown always does.
    /// </summary>
    public FoodTraits CookedFine { get; init; }

    /// <summary>
    /// Whether the person tolerates this ingredient by their own experience, at this amount:
    /// a word with an amount (<see cref="ToleratedUpTo"/>) only covers a line whose grams per
    /// serving are known and at most that amount; unknown grams always count (docs/features/personal-thresholds.md rule 6).
    /// When several words match (two spellings, a plural), the smallest amount counts.
    /// </summary>
    /// <param name="canonicalName">Canonical name of the recipe line.</param>
    /// <param name="grams">Grams of the food per serving, or null when unknown.</param>
    public bool Tolerates(string? canonicalName, decimal? grams = null) =>
        !DoesNotTolerate(canonicalName)
        && (Tolerated ?? []).Any(word => TasteRule.MatchesWhole(word, canonicalName))
        && Covers(UpToFor(canonicalName), grams);

    /// <summary>
    /// The amount the person tolerates this ingredient up to (the smallest of the matching
    /// words with an amount), or null when no matching word has one. For the "why?" text.
    /// </summary>
    public int? UpToFor(string? canonicalName) =>
        (Tolerated ?? []).Where(w => TasteRule.MatchesWhole(w, canonicalName)).Select(UpTo).OfType<int>().Order().FirstOrDefault() is var g and > 0
            ? g
            : null;

    /// <summary>The amount a tolerated word is limited to, or null for any amount.</summary>
    public int? UpTo(string word) =>
        ToleratedUpTo?.FirstOrDefault(e => string.Equals(e.Key, word, StringComparison.OrdinalIgnoreCase)) is { Key: not null } entry
            ? entry.Value
            : null;

    private static bool Covers(int? upTo, decimal? grams) =>
        upTo is not { } limit || (grams is { } g && g <= limit);

    /// <summary>
    /// Whether the person does not tolerate this ingredient by their own experience; a paste of
    /// nothing but that food counts too (<see cref="TasteRule.MatchesFood"/>).
    /// </summary>
    public bool DoesNotTolerate(string? canonicalName) =>
        (NotTolerated ?? []).Any(word => TasteRule.MatchesFood(word, canonicalName));

    /// <summary>Default: both axes active, ingredients assumed to be fresh.</summary>
    public static readonly IntoleranceSettings Default = new(true, true, true);

    /// <summary>Nothing avoided: where a new person starts. The finer switches stand as in <see cref="Default"/>.</summary>
    public static readonly IntoleranceSettings Unrestricted = Default with { HistamineActive = false, LactoseActive = false };

    /// <summary>Whether anything is set that can speak against a food; what the person tolerates only lifts a load.</summary>
    public bool HasRestrictions() =>
        HistamineActive || LactoseActive || EffectiveAvoid != FoodTraits.None || NotTolerated is { Count: > 0 };
}
