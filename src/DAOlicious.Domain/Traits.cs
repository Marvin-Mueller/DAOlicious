namespace DAOlicious.Domain;

/// <summary>
/// Qualitative food traits of an ingredient (ADR 0007): the 14 EU allergens
/// (Regulation (EU) No 1169/2011, Annex II), diet-relevant traits and sugars that matter for
/// an intolerance (fructose, sorbitol and the other FODMAP groups), salicylates, plant families (nightshades)
/// and nickel for a diagnosed nickel allergy, and latex cross-reactions.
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

    /// <summary>Fructans (wheat, rye, barley, onion, garlic, leek, inulin, cashew, pistachio): a FODMAP group.</summary>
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

    /// <summary>
    /// Foods that cross-react with natural rubber latex (latex-fruit syndrome, class I chitinases):
    /// banana, avocado, kiwi and chestnut, the four every source ranks highest. Not one of the
    /// pollen kinds and not heat labile: people react to chestnuts, which are eaten cooked, and only
    /// the avocado allergen is shown to lose its effect when heated.
    /// </summary>
    LatexFruits = 1L << 32,

    // --- Single pulses (subsets of Legumes, LegumeKinds) ---

    /// <summary>Pea, incl. snow peas and pea protein (subset of <see cref="Legumes"/>).</summary>
    Pea = 1L << 33,

    /// <summary>Lentil (subset of <see cref="Legumes"/>).</summary>
    Lentil = 1L << 34,

    /// <summary>Chickpea (subset of <see cref="Legumes"/>).</summary>
    Chickpea = 1L << 35,

    /// <summary>Beans: common, green, broad and mung beans, never soy (subset of <see cref="Legumes"/>).</summary>
    Bean = 1L << 36,

    /// <summary>Fenugreek, a spice that hides in curry powder (subset of <see cref="Legumes"/>).</summary>
    Fenugreek = 1L << 37,

    /// <summary>
    /// Foods that cross-react with ragweed pollen (Ambrosia): melon, watermelon, cucumber, courgette and
    /// banana. One of the pollen kinds under <see cref="PollenFoods"/>; bit 38 because 51-59 were taken.
    /// </summary>
    RagweedPollenFoods = 1L << 38,

    /// <summary>
    /// Foods with the lipid transfer proteins of the peach type (LTP allergy): fruit of the rose family
    /// and tomato. Heat stable, so never "cooked is fine" as with <see cref="BirchPollenFoods"/>.
    /// Hazelnut, walnut, almond and peanut belong to it through <see cref="TraitFamilies"/>.
    /// </summary>
    LtpFoods = 1L << 39,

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
    /// Pollen allergy, kind not known: the parent of the four kinds, like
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

    /// <summary>
    /// Rye, for an allergy or intolerance to this grain alone: rye flour, flakes and bread. Always
    /// next to <see cref="Gluten"/> (<see cref="GrainKinds"/>); wheat, barley and oats do not carry it.
    /// A bread or roll that names no rye may still hold some.
    /// </summary>
    Rye = 1L << 59,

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
