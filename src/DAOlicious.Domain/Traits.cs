namespace DAOlicious.Domain;

/// <summary>
/// Qualitative food traits of an ingredient (ADR 0007): the 14 EU allergens
/// (Regulation (EU) No 1169/2011, Annex II), diet-relevant traits and sugars that matter for
/// an intolerance (fructose, sorbitol and the other FODMAP groups), salicylates, plant families (nightshades)
/// and nickel for a diagnosed nickel allergy.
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

    /// <summary>Honey and other bee products such as beeswax, E 901 (vegetarian, not vegan).</summary>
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
    // --- Other food sensitivities ---

    /// <summary>
    /// Salicylates (dried spices, dried fruit, many berries, tomato paste, honey, mint, tea,
    /// wine): relevant for salicylate sensitivity. Only foods high in every source; values
    /// vary with variety and ripeness, so the data is less certain than the histamine list.
    /// </summary>
    Salicylates = 1L << 30,

    /// <summary>
    /// Nickel-rich foods that low-nickel diets agree on (cocoa, soy, legumes, nuts, oats, whole
    /// grain, buckwheat; canned food depends on the product): relevant for a systemic nickel
    /// allergy diagnosed by a doctor. Content varies with soil and cookware.
    /// </summary>
    Nickel = 1L << 31,

    // --- Single pulses (subsets of Legumes, LegumeKinds) ---

    /// <summary>Pea, incl. snow peas and pea protein (subset of <see cref="Legumes"/>).</summary>
    Pea = 1L << 32,

    /// <summary>Lentil (subset of <see cref="Legumes"/>).</summary>
    Lentil = 1L << 33,

    /// <summary>Chickpea (subset of <see cref="Legumes"/>).</summary>
    Chickpea = 1L << 34,

    /// <summary>Beans: common, green, broad and mung beans, never soy (subset of <see cref="Legumes"/>).</summary>
    Bean = 1L << 35,

    /// <summary>Fenugreek, a spice that hides in curry powder (subset of <see cref="Legumes"/>).</summary>
    Fenugreek = 1L << 36,

    // --- Single tree nuts (subsets of TreeNuts, like Pork under Meat) ---

    /// <summary>Almond (subset of <see cref="TreeNuts"/>).</summary>
    Almond = 1L << 40,

    /// <summary>Hazelnut (subset of <see cref="TreeNuts"/>).</summary>
    Hazelnut = 1L << 41,

    /// <summary>Walnut (subset of <see cref="TreeNuts"/>).</summary>
    Walnut = 1L << 42,

    /// <summary>Cashew (subset of <see cref="TreeNuts"/>).</summary>
    Cashew = 1L << 43,

    /// <summary>Pecan (subset of <see cref="TreeNuts"/>).</summary>
    Pecan = 1L << 44,

    /// <summary>Brazil nut (subset of <see cref="TreeNuts"/>).</summary>
    BrazilNut = 1L << 45,

    /// <summary>Pistachio (subset of <see cref="TreeNuts"/>).</summary>
    Pistachio = 1L << 46,

    /// <summary>Macadamia (subset of <see cref="TreeNuts"/>).</summary>
    Macadamia = 1L << 47,

    // --- Plant families ---

    /// <summary>
    /// Legumes (Fabaceae) eaten as food: beans, lentils, peas, chickpeas, fenugreek.
    /// Soy, peanut and lupin keep their own allergen traits; avoiding legumes covers them
    /// too (<see cref="TraitFamilies"/>), so they are not flagged twice.
    /// </summary>
    Legumes = 1L << 48,

    /// <summary>
    /// Nightshades (Solanaceae): tomato, potato (not sweet potato), bell pepper, chili, paprika
    /// and cayenne powder, aubergine, goji, tomatillo, physalis. Black pepper is no nightshade.
    /// Bit 49: 27-31 and 40-48 are taken by parallel stages (FODMAP, salicylates, nickel, tree nuts, legumes).
    /// </summary>
    Nightshades = 1L << 49,

    // --- Seeds ---

    /// <summary>
    /// Pine nuts: seeds of pine trees, not one of the tree nuts of the EU list (so
    /// <see cref="TreeNuts"/> does not cover them), but a frequent allergy of their own.
    /// Bit 50: 27-31 and 40-49 are taken.
    /// </summary>
    PineNuts = 1L << 50,

    // --- Pollen food syndrome (ADR 0071, cross-reactions of a pollen allergy) ---

    /// <summary>
    /// Pollen allergy, kind not known: the parent of the three kinds below, like
    /// <see cref="TreeNuts"/> over the single nuts (<see cref="PollenKinds"/>). No food carries it
    /// directly; avoiding it avoids every kind.
    /// </summary>
    PollenFoods = 1L << 51,

    /// <summary>
    /// Foods that cross-react with birch pollen (PR-10 proteins): apple, pear, stone fruit,
    /// hazelnut, carrot, celery, soy drink and soy protein.
    /// </summary>
    BirchPollenFoods = 1L << 52,

    /// <summary>Foods that cross-react with grass pollen (profilin): tomato and peanut.</summary>
    GrassPollenFoods = 1L << 53,

    /// <summary>
    /// Foods that cross-react with mugwort pollen (celery-mugwort-spice syndrome): celery, carrot,
    /// mango and the umbellifer spices and herbs.
    /// </summary>
    MugwortPollenFoods = 1L << 54,

    // --- Kinds of meat ---

    /// <summary>
    /// Meat of mammals (beef, veal, pork, lamb, goat, game, rabbit, horse), offal and gelatine:
    /// the carbohydrate alpha-gal they carry triggers the red meat allergy after a tick bite
    /// (alpha-gal syndrome). A subset of <see cref="Meat"/>; poultry and fish are fine
    /// (<see cref="MeatKinds"/>). Bit 55: 51-54 are the pollen traits.
    /// </summary>
    MammalMeat = 1L << 55,

    // --- Grains ---

    /// <summary>
    /// Wheat allergy apart from coeliac disease: wheat and its kinds (spelt, green spelt, einkorn,
    /// emmer, kamut, triticale) and everything made from them, including gluten-free wheat starch.
    /// Barley, rye and oats carry <see cref="Gluten"/> but not this trait. Not a member of
    /// <see cref="Gluten"/>: gluten-free wheat starch is fine for coeliac disease, not for a wheat
    /// allergy, so neither trait covers the other. Bit 56: 51-55 are pollen and mammal meat.
    /// </summary>
    Wheat = 1L << 56,

    /// <summary>
    /// Buckwheat: a knotweed seed, gluten-free and no EU label allergen, so a label need not
    /// warn "may contain" for it; a rare but often severe allergy in its own right. Flour, groats,
    /// soba, buckwheat galettes and blinis. Bit 57: 56 is the wheat allergy.
    /// </summary>
    Buckwheat = 1L << 57,

    // --- Insects ---

    /// <summary>
    /// Insects and what is made of them: mealworms, crickets, insect flour, and the red colour
    /// carmine (E 120) and the glaze shellac (E 904), both from scale insects. No diet without meat includes them, but they are neither
    /// <see cref="Meat"/> (no alpha-gal) nor <see cref="Crustaceans"/> (carmine is no shellfish
    /// warning), so they carry a trait of their own, reached through a diet only.
    /// </summary>
    Insects = 1L << 58,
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

    /// <summary>
    /// The avoided traits plus every member of an avoided family: legumes cover soy, peanut,
    /// lupin and the single pulses (<see cref="LegumeKinds"/>); nuts cover the eight single nuts (<see cref="TreeNutKinds"/>, whose ingest
    /// side also marks generic nuts as "may be any nut"); a pollen allergy of unknown kind
    /// covers birch, grass and mugwort (<see cref="PollenKinds"/>).
    /// </summary>
    public static FoodTraits Expand(FoodTraits avoided) =>
        PollenKinds.WithKinds(TreeNutKinds.WithKinds(avoided.HasFlag(FoodTraits.Legumes) ? avoided | LegumeAllergens | LegumeKinds.All : avoided));

    /// <summary>
    /// Without "nuts" or "legumes" next to a named member: the parent is always set with its kinds,
    /// so what a word names is the almond or the lentil, not nuts or legumes as such.
    /// </summary>
    public static FoodTraits Narrowest(FoodTraits traits)
    {
        var parents = (traits & TreeNutKinds.All) != FoodTraits.None ? FoodTraits.TreeNuts : FoodTraits.None;
        parents |= (traits & LegumeKinds.All) != FoodTraits.None ? FoodTraits.Legumes : FoodTraits.None;
        return traits & ~parents;
    }
}

/// <summary>
/// The eight single tree nuts of the EU list as sub-traits of <see cref="FoodTraits.TreeNuts"/>.
/// "Nuts" still covers every one of them; a single nut flags only that nut.
/// Pure; used at ingest when the traits of an ingredient line are put together.
/// </summary>
public static class TreeNutKinds
{
    /// <summary>All eight single tree nuts.</summary>
    public const FoodTraits All =
        FoodTraits.Almond | FoodTraits.Hazelnut | FoodTraits.Walnut | FoodTraits.Cashew
        | FoodTraits.Pecan | FoodTraits.BrazilNut | FoodTraits.Pistachio | FoodTraits.Macadamia;

    /// <summary>
    /// For what a substitute fixes or a qualifier removes: "nuts" means every single nut too
    /// ("nussfrei", a substitute that fixes nuts). Contained traits use <see cref="Normalize"/>.
    /// </summary>
    public static FoodTraits WithKinds(FoodTraits traits) =>
        traits.HasFlag(FoodTraits.TreeNuts) ? traits | All : traits;

    /// <summary>
    /// Keeps parent and children consistent: a named single nut always carries
    /// <see cref="FoodTraits.TreeNuts"/> too (so "no nuts" still catches it), and nuts that
    /// name no single kind ("Nüsse", "Nussmischung") make every single nut depend on the
    /// product. Nuts in <paramref name="excluded"/> (e.g. "ohne Mandeln") are never added back.
    /// </summary>
    public static (FoodTraits Contains, FoodTraits MayContain) Normalize(
        FoodTraits contains, FoodTraits mayContain, FoodTraits excluded = FoodTraits.None)
    {
        if ((contains & All) != FoodTraits.None)
        {
            contains |= FoodTraits.TreeNuts;
        }

        if ((mayContain & All) != FoodTraits.None && !contains.HasFlag(FoodTraits.TreeNuts))
        {
            mayContain |= FoodTraits.TreeNuts;
        }

        var anyNuts = (contains | mayContain).HasFlag(FoodTraits.TreeNuts);
        if (anyNuts && ((contains | mayContain) & All) == FoodTraits.None)
        {
            mayContain |= All & ~excluded;
        }

        return (contains, mayContain & ~contains);
    }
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
    /// Insects are animals too, and no seafood, so a fish-eater leaves them out as well.
    /// </summary>
    public static FoodTraits Excludes(Diet diet) => diet switch
    {
        Diet.Omnivore => FoodTraits.None,
        Diet.Pescetarian => Flesh | FoodTraits.Insects | FoodTraits.AnimalRennet,
        Diet.Vegetarian => Flesh | Seafood | FoodTraits.Insects | FoodTraits.AnimalRennet,
        Diet.Vegan => Flesh | Seafood | FoodTraits.Insects | FoodTraits.AnimalRennet | AnimalProducts,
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
    string? SubstituteKey)
{
    /// <summary>
    /// The traits the original leaves behind: <see cref="Traits"/>, and for another food (one with
    /// a <see cref="SubstituteKey"/>) every pollen kind too. A pollen cross-reaction belongs to
    /// the food itself (ADR 0071); the substitute brings only its own, so no "fixes" list names them.
    /// </summary>
    public FoodTraits RemovedTraits =>
        string.IsNullOrWhiteSpace(SubstituteKey) ? Traits : Traits | (PollenKinds.All & ~KeptPollen);

    /// <summary>
    /// Pollen kinds of a food that stays in the dish, because the swap changes only another part of the
    /// line: "Glutenfrei Paniertes" for "panierter Sellerie" changes the breading, not the celery.
    /// </summary>
    public FoodTraits KeptPollen { get; init; }

    /// <summary>
    /// The same food, cooked ("fixes": ["Cooked"], docs/features/pollen-food-fit.md point 6): it takes away the
    /// heat-labile pollen kinds of the line, but only for a person who takes them cooked, so the
    /// remaining load keeps them and the runtime lifts them per person (<see cref="TraitHeatRule.RemainingFor"/>).
    /// </summary>
    public bool Cooks { get; init; }
}
