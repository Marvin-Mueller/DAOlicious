namespace DAOlicious.Domain;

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
