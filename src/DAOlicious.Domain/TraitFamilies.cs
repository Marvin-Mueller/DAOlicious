namespace DAOlicious.Domain;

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
    /// Nuts every source names for a lipid transfer protein allergy. Cashew and pistachio are usually
    /// tolerated there, so they stay out.
    /// </summary>
    private const FoodTraits LtpNuts = FoodTraits.Hazelnut | FoodTraits.Walnut | FoodTraits.Almond | FoodTraits.Peanut;

    /// <summary>
    /// The avoided traits plus every member of an avoided family: legumes cover soy, peanut,
    /// lupin and the single pulses (<see cref="LegumeKinds"/>); nuts cover the eight single nuts (<see cref="TreeNutKinds"/>, whose ingest
    /// side also marks generic nuts as "may be any nut"); a pollen allergy of unknown kind
    /// covers birch, grass, mugwort and ragweed (<see cref="PollenKinds"/>); an LTP allergy covers its nuts.
    /// </summary>
    public static FoodTraits Expand(FoodTraits avoided) =>
        PollenKinds.WithKinds(TreeNutKinds.WithKinds(WithMembers(WithMembers(avoided, FoodTraits.Legumes, LegumeAllergens | LegumeKinds.All), FoodTraits.LtpFoods, LtpNuts)));

    /// <summary>
    /// What a food with these traits could be: a general word ("nuts") any of its members. A peach is
    /// none of the nuts an LTP allergy covers as well, so that family only counts for the person.
    /// </summary>
    public static FoodTraits CouldBe(FoodTraits ofFood) => Expand(ofFood & ~FoodTraits.LtpFoods) | ofFood;

    private static FoodTraits WithMembers(FoodTraits avoided, FoodTraits family, FoodTraits members) =>
        avoided.HasFlag(family) ? avoided | members : avoided;

    /// <summary>
    /// For what a substitute fixes or an "ohne" removes: meat, nuts and legumes each mean every
    /// kind below them, gluten means rye. One call for all families, so none is forgotten.
    /// </summary>
    public static FoodTraits WithKinds(FoodTraits traits) =>
        GrainKinds.WithKinds(LegumeKinds.WithKinds(MeatKinds.WithKinds(TreeNutKinds.WithKinds(traits))));

    /// <summary>
    /// Without "nuts" or "legumes" next to a named member: the parent is always set with its kinds,
    /// so what a word names is the almond or the lentil, not nuts or legumes as such. Gluten stays next
    /// to rye: a reader does not know one from the other, and mixed bread has it from wheat too.
    /// </summary>
    public static FoodTraits Narrowest(FoodTraits traits)
    {
        var parents = (traits & TreeNutKinds.All) != FoodTraits.None ? FoodTraits.TreeNuts : FoodTraits.None;
        parents |= (traits & LegumeKinds.All) != FoodTraits.None ? FoodTraits.Legumes : FoodTraits.None;
        return traits & ~parents;
    }
}
