namespace DAOlicious.Domain;

/// <summary>
/// Qualitative food traits of an ingredient (ADR 0007): the 14 EU allergens
/// (Regulation (EU) No 1169/2011, Annex II), diet-relevant traits and sugars that matter for
/// an intolerance (fructose, sorbitol and the other FODMAP groups).
/// Like the histamine load they belong to the ingredient, never to the recipe line.
/// Values are persisted by name, so the bit positions may change; names may not.
/// </summary>
[Flags]
public enum FoodTraits : long
{
    /// <summary>No trait.</summary>
    None = 0,

    // --- EU allergens (Annex II 1169/2011) ---

    /// <summary>Cereals containing gluten: wheat (incl. spelt, khorasan), rye, barley, oats.</summary>
    Gluten = 1L << 0,

    /// <summary>Crustaceans (shrimp, prawns, crab, lobster).</summary>
    Crustaceans = 1L << 1,

    /// <summary>Eggs.</summary>
    Egg = 1L << 2,

    /// <summary>Fish.</summary>
    Fish = 1L << 3,

    /// <summary>Peanuts.</summary>
    Peanut = 1L << 4,

    /// <summary>Soybeans.</summary>
    Soy = 1L << 5,

    /// <summary>Milk (milk protein; independent of lactose).</summary>
    Milk = 1L << 6,

    /// <summary>Tree nuts: almond, hazelnut, walnut, cashew, pecan, Brazil nut, pistachio, macadamia.</summary>
    TreeNuts = 1L << 7,

    /// <summary>Celery (incl. celeriac).</summary>
    Celery = 1L << 8,

    /// <summary>Mustard.</summary>
    Mustard = 1L << 9,

    /// <summary>Sesame seeds.</summary>
    Sesame = 1L << 10,

    /// <summary>Sulphur dioxide and sulphites above 10 mg/kg.</summary>
    Sulphites = 1L << 11,

    /// <summary>Lupin.</summary>
    Lupin = 1L << 12,

    /// <summary>Molluscs (mussels, squid, snails).</summary>
    Molluscs = 1L << 13,

    // --- Diet-relevant traits ---

    /// <summary>Meat or poultry, incl. products made from it (broth, lard, gelatine).</summary>
    Meat = 1L << 20,

    /// <summary>Pork (subset of <see cref="Meat"/>; e.g. for a pork-free diet).</summary>
    Pork = 1L << 21,

    /// <summary>Honey (not vegan).</summary>
    Honey = 1L << 22,

    /// <summary>Animal rennet (e.g. Parmigiano Reggiano): not vegetarian.</summary>
    AnimalRennet = 1L << 23,

    /// <summary>Alcohol (wine, spirits, beer, mirin).</summary>
    Alcohol = 1L << 24,

    // --- Sugars that matter for an intolerance ---

    /// <summary>
    /// Excess free fructose (more fructose than glucose, e.g. apple, pear, mango, honey, agave):
    /// relevant for fructose malabsorption. Only clearly high sources; small amounts and
    /// balanced fruit are not flagged.
    /// </summary>
    Fructose = 1L << 25,

    /// <summary>Sorbitol (stone fruit, apple, pear, the sweetener E 420): relevant for sorbitol intolerance.</summary>
    Sorbitol = 1L << 26,

    // --- FODMAP groups (with fructose, sorbitol and lactose all six) ---

    /// <summary>Fructans (wheat, rye, barley, onion, garlic, leek, inulin): a FODMAP group.</summary>
    Fructans = 1L << 27,

    /// <summary>Galacto-oligosaccharides (legumes, cashew, pistachio): a FODMAP group.</summary>
    Gos = 1L << 28,

    /// <summary>Mannitol (mushrooms, cauliflower, celery stalk, the sweetener E 421): a FODMAP group.</summary>
    Mannitol = 1L << 29,

    // --- Plant families ---

    /// <summary>
    /// Legumes (Fabaceae) eaten as food: beans, lentils, peas, chickpeas, fenugreek.
    /// Soy, peanut and lupin keep their own allergen traits; avoiding legumes covers them
    /// too (<see cref="TraitFamilies"/>), so they are not flagged twice.
    /// </summary>
    Legumes = 1L << 48,
}

/// <summary>
/// The FODMAP groups as traits. The sixth group, lactose, is its own axis
/// (<see cref="IntoleranceSettings.LactoseActive"/>), so "low FODMAP" means these five plus lactose.
/// </summary>
public static class Fodmap
{
    /// <summary>Excess fructose, sorbitol, mannitol, fructans and GOS.</summary>
    public const FoodTraits Traits =
        FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.Mannitol | FoodTraits.Fructans | FoodTraits.Gos;

    /// <summary>Whether a person follows low FODMAP: all five trait groups avoided and lactose on.</summary>
    public static bool IsLowFodmap(IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.LactoseActive && (settings.Avoid & Traits) == Traits;
    }
}

/// <summary>
/// Traits that cover others (ADR 0007): avoiding a family also avoids its members that carry a
/// trait of their own. The ingredient keeps only its most specific trait, so the "why?" text
/// names soy, not "soy and legumes", and recipes rated before the family existed need no new flags.
/// The one place for "avoiding X also avoids Y": new trait hierarchies add their rule here
/// instead of a mechanism of their own.
/// </summary>
public static class TraitFamilies
{
    /// <summary>Legumes with an allergen trait of their own.</summary>
    private const FoodTraits LegumeAllergens = FoodTraits.Soy | FoodTraits.Peanut | FoodTraits.Lupin;

    /// <summary>The avoided traits plus every member of an avoided family.</summary>
    public static FoodTraits Expand(FoodTraits avoided) =>
        avoided.HasFlag(FoodTraits.Legumes) ? avoided | LegumeAllergens : avoided;
}

/// <summary>Diet of a person. A preset that expands to avoided <see cref="FoodTraits"/>.</summary>
public enum Diet
{
    /// <summary>Eats everything.</summary>
    Omnivore = 0,

    /// <summary>No meat, but fish and seafood.</summary>
    Pescetarian = 1,

    /// <summary>No meat, fish or seafood.</summary>
    Vegetarian = 2,

    /// <summary>No animal products.</summary>
    Vegan = 3,
}

/// <summary>Pure mapping from a diet to the traits it excludes.</summary>
public static class DietRules
{
    /// <summary>Animal flesh of any kind.</summary>
    private const FoodTraits Flesh = FoodTraits.Meat | FoodTraits.Pork;

    /// <summary>Fish and seafood.</summary>
    private const FoodTraits Seafood = FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Animal products that are not flesh.</summary>
    private const FoodTraits AnimalProducts = FoodTraits.Milk | FoodTraits.Egg | FoodTraits.Honey;

    /// <summary>
    /// Traits a diet excludes. Animal rennet comes from slaughtered calves, so it counts
    /// for every meat-free diet (vegetarian societies' definition); a person can allow it.
    /// </summary>
    public static FoodTraits Excludes(Diet diet) => diet switch
    {
        Diet.Omnivore => FoodTraits.None,
        Diet.Pescetarian => Flesh | FoodTraits.AnimalRennet,
        Diet.Vegetarian => Flesh | Seafood | FoodTraits.AnimalRennet,
        Diet.Vegan => Flesh | Seafood | FoodTraits.AnimalRennet | AnimalProducts,
        _ => throw new ArgumentOutOfRangeException(nameof(diet), $"Unknown diet: {diet}"),
    };
}

/// <summary>
/// Everything that can make an ingredient (or a substitute) problematic: the intrinsic
/// load on every axis. Used for the substitute's remaining load, so the runtime can check
/// whether a substitution really solves the problem for the chosen people.
/// </summary>
public sealed record IngredientLoad(
    ToleranceClass Histamine,
    bool FreshnessDependent,
    LactoseLoad Lactose,
    FoodTraits Contains,
    FoodTraits MayContain)
{
    /// <summary>A load that is problematic for nobody.</summary>
    public static readonly IngredientLoad Harmless =
        new(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None);

    /// <summary>All traits, certain or product-dependent.</summary>
    public FoodTraits AnyTraits => Contains | MayContain;

    /// <summary>Worst of both loads on every axis (used when a substitute brings its own load).</summary>
    public IngredientLoad Combine(IngredientLoad other)
    {
        ArgumentNullException.ThrowIfNull(other);
        // ToleranceClass: lower value = worse (Avoid = 0).
        var histamine = (ToleranceClass)Math.Min((int)Histamine, (int)other.Histamine);
        var contains = Contains | other.Contains;
        return new IngredientLoad(
            histamine,
            FreshnessDependent || other.FreshnessDependent,
            (LactoseLoad)Math.Max((int)Lactose, (int)other.Lactose),
            contains,
            (MayContain | other.MayContain) & ~contains);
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
    string? SubstituteKey);
