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
    HeatState Heat = HeatState.Unknown)
{
    /// <summary>
    /// The food the recipe makes of a name with two meanings ("Hörnchen" cooked al dente are pasta), decided during
    /// ingest. Only lookups use it: steps, links and the shown name keep <see cref="CanonicalName"/>.
    /// </summary>
    public string? RatedAs { get; init; }

    /// <summary>The name to look the food up by.</summary>
    public string LookupName => string.IsNullOrWhiteSpace(RatedAs) ? CanonicalName : RatedAs;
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
// Lookup interfaces (implementations in DAOlicious.Knowledge)
// ---------------------------------------------------------------------------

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
