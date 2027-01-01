namespace DAOlicious.Domain;

/// <summary>
/// Rye under <see cref="FoodTraits.Gluten"/>, for people who react to this grain only. Unlike the
/// kinds of nuts it is no reading of "gluten": plain flour is wheat, so gluten without a named
/// grain does not mean rye. <see cref="FoodTraits.Wheat"/> is no kind of gluten, because
/// gluten-free wheat starch is wheat too. Pure.
/// </summary>
public static class GrainKinds
{
    /// <summary>
    /// Folded parts of names (<see cref="Folded"/>) that stand for rye itself, for bakes made from wheat
    /// that often hold rye as well, and for what is made from them; plain flour, pasta and cakes do not.
    /// "plaetzchen" is here for the fried patties of that name.
    /// </summary>
    private static readonly string[] RyeOrMixedBakes =
    [
        "roggen", "triticale",
        "brot", "broet", "buerli", "weggli", "schrippe", "semmel", "toast", "sauerteig", "backware", "lebkuchen", "printen", "honigkuchen", "pfefferkuchen", "pfeffern",
        "laugen", "brez", "bagel", "broesel", "broesmeli", "brosmen", "panier", "weckmehl", "crouton", "knoedel", "nugget", "nusperli", "torpedo garnelen", "fischstaebli", "fischstick",
        "backfisch", "knusperfisch", "kibbeling", "fischburger", "backhendl", "backcamembert", "back camembert", "tonkatsu", "cordon bleu", "pretzel", "naschwerkgebaeck",
        "fischstaebchen", "fish finger", "fish stick", "batonnet", "frikadelle", "koettbullar", "kottbullar", "hacktaetschli", "krokette", "plaetzchen",
    ];

    /// <summary>For what a substitute fixes or a qualifier removes: without gluten there is no rye.</summary>
    public static FoodTraits WithKinds(FoodTraits traits) =>
        traits.HasFlag(FoodTraits.Gluten) ? traits | FoodTraits.Rye : traits;

    /// <summary>
    /// Whether a flag rated before the rye trait existed may be rye: gluten that is not wheat,
    /// a name with rye in it (the wheat of "Weizen-Roggenmehl" says nothing about the rest), and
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
                || Array.Exists(RyeOrMixedBakes, b => Folded(name).Contains(b, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Whether "may contain" traits read before the rye trait existed leave rye open: gluten next to
    /// wheat was stored alike for "wheat", "wheat and other cereals" and wheat next to rye.
    /// </summary>
    /// <param name="traces">Stored traits of the "may contain" list.</param>
    public static bool OldTracesMayBeRye(FoodTraits traces) =>
        traces.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat) && !traces.HasFlag(FoodTraits.Rye);

    private static string Folded(string name) => name
        .Replace("\u00e4", "ae", StringComparison.OrdinalIgnoreCase)
        .Replace("\u00f6", "oe", StringComparison.OrdinalIgnoreCase)
        .Replace("\u00fc", "ue", StringComparison.OrdinalIgnoreCase)
        .Replace("\u00e2", "a", StringComparison.OrdinalIgnoreCase);
}
