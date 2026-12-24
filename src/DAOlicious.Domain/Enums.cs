namespace DAOlicious.Domain;

/// <summary>Traffic-light verdict for a recipe.</summary>
public enum Verdict
{
    /// <summary>Tolerated as-is.</summary>
    Green = 0,

    /// <summary>Tolerated with labelled substitutions.</summary>
    Yellow = 1,

    /// <summary>A structurally defining ingredient is problematic and cannot reasonably be replaced.</summary>
    Red = 2,
}

/// <summary>Structural role of an ingredient in the recipe (determined during ingest).</summary>
public enum StructuralRole
{
    /// <summary>Decorative garnish — can be omitted without issue.</summary>
    Garnish = 0,

    /// <summary>Supporting element — can be omitted or substituted.</summary>
    Supporting = 1,

    /// <summary>Defining ingredient — the recipe does not make sense without it.</summary>
    Defining = 2,
}

/// <summary>Quality of a substitution from the perspective of the dish character.</summary>
public enum SubstitutionQuality
{
    /// <summary>Equivalent replacement — no perceptible difference.</summary>
    Equivalent = 0,

    /// <summary>Acceptable replacement — minor difference.</summary>
    Acceptable = 1,

    /// <summary>Noticeable replacement — perceptible change to the dish.</summary>
    Noticeable = 2,
}

/// <summary>
/// Whether a recipe line reaches the plate raw or heated (ADR 0071), decided at ingest from
/// the cooking context and the steps. Only stored on flags that carry a pollen trait.
/// </summary>
public enum HeatState
{
    /// <summary>No clear sign either way; counts as raw (nothing turns heated by guessing).</summary>
    Unknown = 0,

    /// <summary>Served raw (garnish, topping, "roh", "nach dem Backen").</summary>
    Raw = 1,

    /// <summary>Cooked, baked or fried by every step that names it.</summary>
    Heated = 2,
}

/// <summary>Cooking/usage context for context-dependent substitutions.</summary>
public enum CookingContext
{
    /// <summary>Applies in any context.</summary>
    Any = 0,

    /// <summary>High-heat searing or frying.</summary>
    Searing = 1,

    /// <summary>Oven baking.</summary>
    Baking = 2,

    /// <summary>Raw topping or garnish.</summary>
    RawTopping = 3,

    /// <summary>Sauce or liquid base.</summary>
    Sauce = 4,
}

/// <summary>Histamine tolerance class according to SIGHI (categorical, not numeric 0-3).</summary>
public enum ToleranceClass
{
    /// <summary>Must be avoided.</summary>
    Avoid = 0,

    /// <summary>Uncertain — test individually.</summary>
    Uncertain = 1,

    /// <summary>Well tolerated.</summary>
    WellTolerated = 2,
}

/// <summary>Lactose load — nearly binary; Low is for residual lactose in hard cheese/butter.</summary>
public enum LactoseLoad
{
    /// <summary>No lactose.</summary>
    None = 0,

    /// <summary>Low residual lactose (hard cheese, clarified butter) — generally below threshold.</summary>
    Low = 1,

    /// <summary>High lactose — problematic for lactose-intolerant individuals.</summary>
    High = 2,
}

/// <summary>Histamine mechanisms from SIGHI page 4 (flags can be combined).</summary>
[Flags]
public enum HistamineMechanisms
{
    /// <summary>No mechanism flagged.</summary>
    None = 0,

    /// <summary>High histamine content.</summary>
    HighHistamineContent = 1 << 0,

    /// <summary>Other biogenic amines.</summary>
    OtherBiogenicAmines = 1 << 1,

    /// <summary>Histamine liberator.</summary>
    HistamineLiberator = 1 << 2,

    /// <summary>DAO inhibitor (diamine oxidase inhibitor).</summary>
    DaoInhibitor = 1 << 3,

    /// <summary>Increases intestinal permeability.</summary>
    GutPermeability = 1 << 4,
}

/// <summary>SIGHI food category (PDF rows).</summary>
public enum SighiCategory
{
    /// <summary>General / uncategorised.</summary>
    General = 0,

    /// <summary>Meat and eggs.</summary>
    MeatEggs = 1,

    /// <summary>Fish and seafood.</summary>
    Fish = 2,

    /// <summary>Dairy products.</summary>
    Dairy = 3,

    /// <summary>Grains and grain products.</summary>
    Grains = 4,

    /// <summary>Vegetables and mushrooms.</summary>
    VegetablesMushrooms = 5,

    /// <summary>Fruits, nuts and seeds.</summary>
    FruitsNutsSeeds = 6,

    /// <summary>Fats and oils.</summary>
    FatsOils = 7,

    /// <summary>Spices and condiments.</summary>
    Spices = 8,

    /// <summary>Sweets and confectionery.</summary>
    Sweets = 9,

    /// <summary>Beverages.</summary>
    Beverages = 10,

    /// <summary>Other / miscellaneous.</summary>
    Other = 11,
}

/// <summary>
/// How much of a dose-sensitive trait (fructose, sorbitol) one serving of a recipe line brings,
/// decided at ingest from the amount per serving and a published threshold (ADR 0028).
/// </summary>
public enum DoseClass
{
    /// <summary>No amount, no servings, an unknown unit or no content data: always counts.</summary>
    Unknown = 0,

    /// <summary>Below the published threshold per serving.</summary>
    Small = 1,

    /// <summary>At or above the threshold per serving.</summary>
    Large = 2,
}

/// <summary>
/// Which rating lists do not know a recipe line (ADR 0070), decided at ingest. Stored on the
/// line's flag; the runtime only compares it with a person's settings.
/// </summary>
public enum KnowledgeGap
{
    /// <summary>Every list that matters knows the line.</summary>
    None = 0,

    /// <summary>No rating list knows the line at all: it could carry anything.</summary>
    Unknown = 1,

    /// <summary>Allergens and lactose were checked, but the histamine list does not name the line.</summary>
    Histamine = 2,

    /// <summary>The histamine list knows the line, but nobody checked its allergens and lactose.</summary>
    Allergens = 3,

    /// <summary>
    /// A line of a product's full ingredient list whose EU allergens and lactose the label would name, but not
    /// what else is in it: "Aroma" need not say that it holds meat or alcohol (<see cref="LabelledTraits"/>).
    /// </summary>
    Unlabelled = 4,
}
