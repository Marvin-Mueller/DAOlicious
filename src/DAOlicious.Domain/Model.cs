namespace DAOlicious.Domain;

// ---------------------------------------------------------------------------
// Intrinsic load — belongs to the knowledge base (Ingredient / IntoleranceProfile)
// ---------------------------------------------------------------------------

/// <summary>Histamine profile of an ingredient according to SIGHI.</summary>
public sealed record HistamineProfile(
    ToleranceClass Class,
    HistamineMechanisms Mechanisms,
    /// <summary>true = load depends on freshness/ripeness (e.g. fish, meat).</summary>
    bool FreshnessDependent);

public sealed record LactoseProfile(LactoseLoad Load);

/// <summary>
/// Combined intrinsic profile of an ingredient: histamine, lactose and food traits
/// (allergens, diet; ADR 0007).
/// </summary>
public sealed record IntoleranceProfile(HistamineProfile Histamine, LactoseProfile Lactose)
{
    /// <summary>Traits the ingredient certainly has (e.g. gluten in wheat flour).</summary>
    public FoodTraits Contains { get; init; }

    /// <summary>Traits that depend on the product (e.g. gluten in stock cubes): check the label.</summary>
    public FoodTraits MayContain { get; init; }

    /// <summary>Pollen kinds of the ingredient whose cross-reaction cooking removes (ADR 0071); the rest is heat stable.</summary>
    public FoodTraits HeatLabile { get; init; }

    /// <summary>The profile as a load on every axis.</summary>
    public IngredientLoad ToLoad() =>
        new(Histamine.Class, Histamine.FreshnessDependent, Lactose.Load, Contains, MayContain & ~Contains);
}

public sealed record Ingredient(
    string CanonicalName,
    string DisplayName,
    IntoleranceProfile Profile,
    SighiCategory Category);

// ---------------------------------------------------------------------------
// Recipe side — structural role belongs to RecipeIngredient, not to the ingredient
// ---------------------------------------------------------------------------

public sealed record Quantity(decimal Amount, string Unit);

/// <summary>
/// An ingredient in a concrete recipe (incl. structural role and cooking context,
/// both determined during ingest). Like the role, the context belongs to the recipe
/// line, never to the ingredient: "Butter zum Anbraten" vs. butter in a cake batter.
/// </summary>
public sealed record RecipeIngredient(
    string RawText,
    string CanonicalName,
    Quantity? Amount,
    StructuralRole Role,
    CookingContext Context = CookingContext.Any,
    /// <summary>Raw or heated on the plate (ADR 0071, ingest); unknown counts as raw.</summary>
    HeatState Heat = HeatState.Unknown);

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
}

/// <summary>
/// Assessment result of a recipe for one set of intolerance settings (or a group of people).
/// The expensive part (lookups, roles, substitutions) happens once during ingest; the
/// verdict itself is a cheap comparison over the persisted flags (<see cref="VerdictRule"/>).
/// </summary>
public sealed record RecipeAssessment(
    Verdict Verdict,
    /// <summary>true = at least one Defining ingredient is problematic and cannot be replaced.</summary>
    bool HasUnfixableCore,
    IReadOnlyList<FlaggedIngredient> Flags,
    /// <summary>
    /// true = Yellow only because a line is on none of the lists that count for the audience
    /// (ADR 0074): nothing to replace, the cook checks the named lines ("Ungeprüft").
    /// </summary>
    bool Uncertain = false);

/// <summary>Recipe with its assessment for the default settings.</summary>
public sealed record Recipe(
    string Id,
    string Title,
    string SourceUrl,
    IReadOnlyList<RecipeIngredient> Ingredients,
    RecipeAssessment Assessment);

// ---------------------------------------------------------------------------
// Settings + lookup interfaces (implementations in DAOlicious.Knowledge)
// ---------------------------------------------------------------------------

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
}

public interface IIntoleranceProfileLookup
{
    /// <returns>Profile, or null if the ingredient is unknown.</returns>
    IntoleranceProfile? LookupProfile(string canonicalName);

    /// <summary>
    /// Looks up the profile using the canonical name and the original recipe line
    /// (compound words, qualifiers like "glutenfrei"). Default: canonical name only.
    /// </summary>
    IntoleranceProfile? LookupProfile(string canonicalName, string rawText) => LookupProfile(canonicalName);

    string DisplayName(string canonicalName);
    string DisplayName(string canonicalName, string rawText) => DisplayName(canonicalName);

    /// <summary>
    /// Which rating lists do not know the line (ADR 0070). Default: a line without any profile is
    /// unknown; lookups that know their lists apart (the knowledge base) also name histamine and allergen gaps.
    /// </summary>
    KnowledgeGap GapOf(string canonicalName, string rawText) =>
        LookupProfile(canonicalName, rawText) is null ? KnowledgeGap.Unknown : KnowledgeGap.None;

    /// <summary>
    /// Whether the name leaves open which food it is ("Gemüse", "Filet"): the lists only say what
    /// may be in it. Default: no name does.
    /// </summary>
    bool LeavesFoodOpen(string canonicalName, string rawText) => false;
}

public interface ISubstitutionLookup
{
    /// <returns>Best matching substitution, or null.</returns>
    Substitution? Find(string canonicalName, CookingContext context);

    /// <summary>
    /// All candidates in order of preference, each with <see cref="Substitution.Fixes"/>.
    /// Default: the single best match from <see cref="Find"/>.
    /// </summary>
    IReadOnlyList<Substitution> FindAll(string canonicalName, string rawText, CookingContext context) =>
        Find(canonicalName, context) is { } single ? [single] : [];
}
