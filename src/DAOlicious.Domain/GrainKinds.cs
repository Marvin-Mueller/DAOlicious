namespace DAOlicious.Domain;

/// <summary>
/// Rye under <see cref="FoodTraits.Gluten"/>, for people who react to this grain only. Unlike the
/// kinds of nuts it is no reading of "gluten": plain flour is wheat, so gluten without a named
/// grain does not mean rye. <see cref="FoodTraits.Wheat"/> is no kind of gluten, because
/// gluten-free wheat starch is wheat too. Pure.
/// </summary>
public static class GrainKinds
{
    /// <summary>Bakes made from wheat that often hold rye as well, and what is made from them; plain flour, pasta and cakes do not.</summary>
    private static readonly string[] MixedBakes =
    [
        "brot", "bröt", "bürli", "schrippe", "semmel", "toast", "sauerteig", "backware", "lebkuchen", "printen", "honigkuchen", "pfefferkuchen", "pfeffern",
        "laugen", "brez", "bagel", "brösel", "brösmeli", "brosmen", "panier", "weckmehl", "crouton", "knödel", "nugget", "tonkatsu", "cordon bleu",
        "fischstäbchen", "frikadelle", "köttbullar", "hacktätschli",
    ];

    /// <summary>For what a substitute fixes or a qualifier removes: without gluten there is no rye.</summary>
    public static FoodTraits WithKinds(FoodTraits traits) =>
        traits.HasFlag(FoodTraits.Gluten) ? traits | FoodTraits.Rye : traits;

    /// <summary>
    /// Whether a flag rated before the rye trait existed may be rye: gluten that is not wheat, and
    /// bread, which often mixes both (never a false "fine" for someone who avoids rye only).
    /// </summary>
    /// <param name="contains">Stored traits of the ingredient.</param>
    /// <param name="mayContain">Stored traits that depend on the product.</param>
    /// <param name="name">German name of the ingredient.</param>
    public static bool OldFlagMayBeRye(FoodTraits contains, FoodTraits mayContain, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return (contains | mayContain).HasFlag(FoodTraits.Gluten)
            && !(contains | mayContain).HasFlag(FoodTraits.Rye)
            && (!contains.HasFlag(FoodTraits.Wheat)
                || Array.Exists(MixedBakes, b => name.Contains(b, StringComparison.OrdinalIgnoreCase)));
    }
}
