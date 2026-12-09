namespace DAOlicious.Domain;

/// <summary>
/// Kinds of meat under <see cref="FoodTraits.Meat"/>: pork is mammal meat, mammal meat is meat
/// (alpha-gal trait). Like <see cref="TreeNutKinds"/> it keeps parent and children consistent at
/// ingest, so the knowledge base names a kind only where the word says it.
/// Pure; used when the traits of an ingredient line are put together.
/// </summary>
public static class MeatKinds
{
    /// <summary>Every kind below meat.</summary>
    public const FoodTraits All = FoodTraits.MammalMeat | FoodTraits.Pork;

    /// <summary>
    /// For what a substitute fixes or a qualifier removes: a meat-free substitute or "vegan"
    /// removes every kind of meat, poultry instead of beef removes pork too.
    /// </summary>
    public static FoodTraits WithKinds(FoodTraits traits)
    {
        if (traits.HasFlag(FoodTraits.Meat))
        {
            traits |= All;
        }

        return traits.HasFlag(FoodTraits.MammalMeat) ? traits | FoodTraits.Pork : traits;
    }

    /// <summary>
    /// Fills in the kinds of one knowledge-base entry: pork is mammal meat, mammal meat is meat,
    /// and meat that names no species ("Fleisch", "Brühe", "Wurst") may be mammal meat. An entry
    /// that names its species (<paramref name="namesSpecies"/>: "Huhn", "Rind") says it itself.
    /// </summary>
    public static (FoodTraits Contains, FoodTraits MayContain) Normalize(
        FoodTraits contains, FoodTraits mayContain, bool namesSpecies)
    {
        if (contains.HasFlag(FoodTraits.Pork))
        {
            contains |= FoodTraits.MammalMeat;
        }

        if (contains.HasFlag(FoodTraits.MammalMeat))
        {
            contains |= FoodTraits.Meat;
        }

        if (mayContain.HasFlag(FoodTraits.Pork))
        {
            mayContain |= FoodTraits.MammalMeat;
        }

        if (mayContain.HasFlag(FoodTraits.MammalMeat))
        {
            mayContain |= FoodTraits.Meat;
        }

        var anyMeat = (contains | mayContain).HasFlag(FoodTraits.Meat);
        if (anyMeat && !namesSpecies && !(contains | mayContain).HasFlag(FoodTraits.MammalMeat))
        {
            mayContain |= FoodTraits.MammalMeat;
        }

        return (contains, mayContain & ~contains);
    }

    /// <summary>
    /// Settles a generic meat line to the species its recipe names (the title, at ingest):
    /// <paramref name="species"/> is the kinds of that meat (none for poultry, mammal meat for
    /// beef or lamb, both for pork). What the line "may be" of the kinds is then decided.
    /// </summary>
    public static (FoodTraits Contains, FoodTraits MayContain) Settle(
        FoodTraits contains, FoodTraits mayContain, FoodTraits species)
    {
        var kinds = species & All;
        return (contains | kinds, mayContain & ~All);
    }
}
