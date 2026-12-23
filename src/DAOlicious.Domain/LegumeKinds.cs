namespace DAOlicious.Domain;

/// <summary>
/// The single legumes under <see cref="FoodTraits.Legumes"/>, for people who react to some of them
/// only: being sensitised to several is frequent, reacting to several is not. Soy, peanut and lupin
/// keep their EU allergen traits and are covered by <see cref="TraitFamilies"/>. Pure.
/// </summary>
public static class LegumeKinds
{
    /// <summary>What a word like "Hülsenfrüchte" can mean: any pulse, but not the spice fenugreek.</summary>
    public const FoodTraits Pulses = FoodTraits.Pea | FoodTraits.Lentil | FoodTraits.Chickpea | FoodTraits.Bean;

    /// <summary>Every kind below legumes.</summary>
    public const FoodTraits All = Pulses | FoodTraits.Fenugreek;

    /// <summary>For what a substitute fixes or an "ohne" removes: "legumes" means every kind too.</summary>
    public static FoodTraits WithKinds(FoodTraits traits) =>
        traits.HasFlag(FoodTraits.Legumes) ? traits | All : traits;

    /// <summary>
    /// Fills in one knowledge-base entry: a named kind is a legume too, and legumes that name no
    /// kind ("Hülsenfrüchte", plant-based mince) may be any pulse.
    /// </summary>
    public static (FoodTraits Contains, FoodTraits MayContain) Normalize(
        (FoodTraits Contains, FoodTraits MayContain) traits)
    {
        var (contains, may) = WithParent(traits.Contains, traits.MayContain);
        return NamesNoKind(contains, may) ? (contains, may | Pulses) : (contains, may);
    }

    /// <summary>
    /// A stored flag as the runtime reads it: one rated before the kinds existed says only
    /// "legumes", so it may be any kind (never a false "fine" for someone who avoids peas only).
    /// </summary>
    public static (FoodTraits Contains, FoodTraits MayContain) FromStored(FoodTraits contains, FoodTraits mayContain) =>
        NamesNoKind(contains, mayContain) ? (contains, mayContain | All) : (contains, mayContain);

    /// <summary>
    /// What a line may contain once an "ohne" took kinds away: "Currypulver ohne Bockshornklee"
    /// leaves no kind open, so it may no longer contain legumes either.
    /// </summary>
    public static FoodTraits Settled(FoodTraits mayContain) =>
        (mayContain & All) == FoodTraits.None ? mayContain & ~FoodTraits.Legumes : mayContain;

    private static bool NamesNoKind(FoodTraits contains, FoodTraits mayContain) =>
        (contains | mayContain).HasFlag(FoodTraits.Legumes) && ((contains | mayContain) & All) == FoodTraits.None;

    private static (FoodTraits Contains, FoodTraits MayContain) WithParent(FoodTraits contains, FoodTraits mayContain)
    {
        contains |= (contains & All) != FoodTraits.None ? FoodTraits.Legumes : FoodTraits.None;
        mayContain |= (mayContain & All) != FoodTraits.None ? FoodTraits.Legumes : FoodTraits.None;
        return (contains, mayContain & ~contains);
    }
}
