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

/// <summary>Lactose profile of an ingredient.</summary>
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

/// <summary>Known ingredient from the knowledge base.</summary>
public sealed record Ingredient(
    string CanonicalName,
    string DisplayName,
    IntoleranceProfile Profile,
    SighiCategory Category);

// ---------------------------------------------------------------------------
// Recipe side — structural role belongs to RecipeIngredient, not to the ingredient
// ---------------------------------------------------------------------------

/// <summary>Quantity specification (optional).</summary>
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

/// <summary>Suggested substitution for a problematic ingredient.</summary>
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
    /// What to look for when buying the substitute ("in a can, at least 15 % fat"), from the
    /// knowledge base; null = no hint. Display only, never part of the rating.
    /// </summary>
    public string? Product { get; init; }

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
    FoodTraits HeatLabile = FoodTraits.None)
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

/// <summary>
/// Assessment result of a recipe for one set of intolerance settings (or a group of people).
/// The expensive part (lookups, roles, substitutions) happens once during ingest; the
/// verdict itself is a cheap comparison over the persisted flags (<see cref="VerdictRule"/>).
/// </summary>
public sealed record RecipeAssessment(
    Verdict Verdict,
    /// <summary>true = at least one Defining ingredient is problematic and cannot be replaced.</summary>
    bool HasUnfixableCore,
    IReadOnlyList<FlaggedIngredient> Flags);

/// <summary>Recipe with embedded assessment (for two fixed users, BRIEF §5).</summary>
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
/// per settings at runtime via <see cref="VerdictRule"/> (BRIEF §5).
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
    /// </summary>
    /// <param name="canonicalName">Canonical name of the recipe line.</param>
    /// <param name="grams">Grams of the food per serving, or null when unknown.</param>
    public bool Tolerates(string? canonicalName, decimal? grams = null) =>
        !DoesNotTolerate(canonicalName)
        && (Tolerated ?? []).Any(word => TasteRule.MatchesWhole(word, canonicalName) && Covers(UpTo(word), grams));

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

    /// <summary>Whether the person does not tolerate this ingredient by their own experience.</summary>
    public bool DoesNotTolerate(string? canonicalName) =>
        (NotTolerated ?? []).Any(word => TasteRule.Matches(word, canonicalName));

    /// <summary>Default: both axes active, ingredients assumed to be fresh.</summary>
    public static readonly IntoleranceSettings Default = new(true, true, true);
}

/// <summary>A person with their own intolerance settings (e.g. one of the two household members).</summary>
/// <param name="Dislikes">
/// Ingredients the person does not like (taste, ADR 0006): a second axis next to the traffic light
/// that never changes the verdict (<see cref="TasteRule"/>). null or empty = none.
/// </param>
public sealed record PersonProfile(string Id, string Name, IntoleranceSettings Settings, IReadOnlyList<string>? Dislikes = null)
{
    /// <summary>
    /// Which nutrition score the recipe list shows for this person (ADR 0031, point 9; wish 12e).
    /// Not an intolerance setting: it never touches the verdict.
    /// </summary>
    public ListScore ListScore { get; init; }

    /// <summary>
    /// Age band of the person (docs/plans/kids.md, wish 26b): children eat smaller portions. Only scales
    /// amounts; intolerances and the verdict are the same as for adults.
    /// </summary>
    public AgeGroup AgeGroup { get; init; }

    /// <summary>
    /// "Mag es mild" (docs/plans/kids.md point 4): lines stamped hot at ingest get a quiet taste note for
    /// this person (<see cref="TasteRule.FindHot"/>). A taste, never part of the verdict.
    /// Null until the switch is saved: then the age band decides (<see cref="LikesMild"/>), so
    /// children stored before the switch existed are covered too.
    /// </summary>
    public bool? Mild { get; init; }

    /// <summary>Whether this person likes it mild: the saved switch, otherwise the default of the age band.</summary>
    public bool LikesMild() => Mild ?? MildByDefault(AgeGroup);

    /// <summary>Whether a band starts with "Mag es mild" switched on when it is chosen (1 to 6 years, docs/plans/kids.md).</summary>
    public static bool MildByDefault(AgeGroup group) => group is AgeGroup.Toddler or AgeGroup.Small;

    /// <summary>
    /// Set when the person is a guest who answered an invitation for one meal (docs/features/guests.md);
    /// null for the household's own people (and in every older <c>profiles.json</c>).
    /// </summary>
    public GuestVisit? Guest { get; init; }

    /// <summary>True for a guest whose meal day lies before <paramref name="today"/> (and who is not kept).</summary>
    public bool IsPastGuest(DateOnly today) => Guest is { } visit && visit.IsOver(today);
}

/// <summary>
/// Marks a person as a guest of one meal (docs/features/guests.md): they answered an invitation link and
/// are deleted the day after, unless they asked to be kept and the host confirms.
/// </summary>
/// <param name="InviteId">The invitation they answered.</param>
/// <param name="Day">Day of the meal (household's local date).</param>
/// <param name="Keep">The guest asked to be kept for next time; the host decides.</param>
/// <param name="EditHash">SHA-256 of the edit secret in the guest's cookie (base64url).</param>
public sealed record GuestVisit(string InviteId, DateOnly Day, bool Keep = false, string? EditHash = null)
{
    /// <summary>How long a kept guest waits for the host's decision after the meal.</summary>
    public const int KeepDecisionDays = 7;

    /// <summary>
    /// True once the meal day is over. A guest who asked to be kept stays until the host
    /// decides, at most <see cref="KeepDecisionDays"/> days.
    /// </summary>
    public bool IsOver(DateOnly today) => Keep ? Day.AddDays(KeepDecisionDays) < today : Day < today;

    /// <summary>True when the guest asked to be kept and the meal is over (waiting for the host).</summary>
    public bool AwaitsKeepDecision(DateOnly today) => Keep && Day < today && !IsOver(today);
}

/// <summary>
/// Age band of a person (docs/plans/kids.md): the D-A-CH reference value bands for energy, so each band
/// has one published guide value. <see cref="Adult"/> (13 and up) is the default.
/// </summary>
public enum AgeGroup
{
    /// <summary>13 years and older.</summary>
    Adult = 0,

    /// <summary>Child, 10 to 12 years.</summary>
    Older = 1,

    /// <summary>Child, 7 to 9 years.</summary>
    School = 2,

    /// <summary>Child, 4 to 6 years.</summary>
    Small = 3,

    /// <summary>Child, 1 to 3 years.</summary>
    Toddler = 4,
}

/// <summary>The score a person wants in the recipe list (ADR 0031): none by default.</summary>
public enum ListScore
{
    /// <summary>No score in the list.</summary>
    None = 0,

    /// <summary>Nutri-Score letter, computed with the 2023 method.</summary>
    NutriScore = 1,

    /// <summary>Balanced plate: how many of vegetables, protein and starch the dish has.</summary>
    Plate = 2,
}

/// <summary>Look up intolerance profiles from the knowledge base.</summary>
public interface IIntoleranceProfileLookup
{
    /// <returns>Profile, or null if the ingredient is unknown.</returns>
    IntoleranceProfile? LookupProfile(string canonicalName);

    /// <summary>
    /// Looks up the profile using the canonical name and the original recipe line
    /// (compound words, qualifiers like "glutenfrei"). Default: canonical name only.
    /// </summary>
    IntoleranceProfile? LookupProfile(string canonicalName, string rawText) => LookupProfile(canonicalName);

    /// <summary>Returns the display name for the given canonical name.</summary>
    string DisplayName(string canonicalName);

    /// <summary>
    /// Which rating lists do not know the line (ADR 0070). Default: a line without any profile is
    /// unknown; lookups that know their lists apart (the knowledge base) also name histamine gaps.
    /// </summary>
    KnowledgeGap GapOf(string canonicalName, string rawText) =>
        LookupProfile(canonicalName, rawText) is null ? KnowledgeGap.Unknown : KnowledgeGap.None;
}

/// <summary>Look up substitutions from the curated substitution knowledge base.</summary>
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
