namespace DAOlicious.Web.Shopping;

/// <summary>
/// Own brands of the Swiss chains: who sells a product when only its brand is known
/// (docs/features/learned-market.md lists the sources). Only for the brand field of a product, never for
/// free text: several names are ordinary words. Labels that several chains use are left out. Pure.
/// </summary>
public static class OwnBrands
{
    /// <summary>So many different products of one chain settle where somebody is shopping; one is only a hint.</summary>
    public const int Enough = 2;

    /// <summary>Chain key as in <see cref="MarketChains"/> per brand, old and new names side by side.</summary>
    private static readonly Dictionary<string, string> Chains = new(StringComparer.OrdinalIgnoreCase)
    {
        ["M-Budget"] = "migros",
        ["M-Classic"] = "migros",
        ["Anna's Best"] = "migros",
        ["Farmer"] = "migros",
        ["Bl\u00E9vita"] = "migros",
        ["aha!"] = "migros",
        ["V-Love"] = "migros",
        ["Oh!"] = "migros",
        ["Prix Garantie"] = "coop",
        ["Naturaplan"] = "coop",
        ["Betty Bossi"] = "coop",
        ["Jamadu"] = "coop",
        ["Karma"] = "coop",
        ["Qualit\u00E9 & Prix"] = "coop",
        ["Primess"] = "denner",
        ["Retour aux sources"] = "aldi",
        ["Saveurs Suisses"] = "aldi",
        ["Ma\u00EEtre Boulanger"] = "aldi",
        ["Milbona"] = "lidl",
        ["Fromani"] = "lidl",
        ["Maestade"] = "lidl",
        ["Bonvalle"] = "lidl",
        ["Qualit\u00E9 Suisse"] = "lidl",
        ["Feins vom Dorf"] = "volg",
        ["Natur Pur"] = "spar",
        ["Nat\u00FCrlich vom Hof"] = "landi",
    };

    /// <summary>Chains that put their own name on products, alone or before the line ("Coop Free From").</summary>
    private static readonly string[] Names = ["migros", "coop", "denner", "volg", "spar"];

    /// <summary>The chain that sells the brands of one product (comma-separated); null when none or several do.</summary>
    public static string? ChainOf(string? brands)
    {
        var chains = (brands ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(b => b.Replace('\u2019', '\''))
            .Select(b => Chains.GetValueOrDefault(b) ?? Names.FirstOrDefault(n => Starts(b, n)))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return chains is [var only] ? only : null;
    }

    /// <summary>
    /// Where these different products were bought: the one chain that <see cref="Enough"/> of them
    /// belong to. Null when there are fewer, or when products of two chains lie side by side.
    /// </summary>
    /// <param name="brands">The brand field of each product.</param>
    public static string? ChainOfTrip(IEnumerable<string?> brands)
    {
        ArgumentNullException.ThrowIfNull(brands);
        var chains = brands.Select(ChainOf).OfType<string>().ToList();
        return chains.Count >= Enough && chains.TrueForAll(c => c == chains[0]) ? chains[0] : null;
    }

    private static bool Starts(string brand, string name) =>
        brand.StartsWith(name, StringComparison.OrdinalIgnoreCase) && (brand.Length == name.Length || brand[name.Length] == ' ');
}
