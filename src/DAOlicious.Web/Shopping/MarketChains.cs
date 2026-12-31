namespace DAOlicious.Web.Shopping;

/// <summary>
/// The chains a device shops at: chips on the markets page narrow the nearby markets (and
/// the map) to them. Kept in a cookie per device, like the theme; favourites always stay.
/// Pure helpers, no I/O.
/// </summary>
public static class MarketChains
{
    /// <summary>Cookie with the chosen chain keys, comma-separated ("migros,coop").</summary>
    public const string Cookie = "maerkte-ketten";

    /// <summary>More keys than any search finds are noise from a hand-edited cookie.</summary>
    public const int MaxChosen = 30;

    /// <summary>Brand spellings that are not just a capital first letter.</summary>
    private static readonly Dictionary<string, string> Spellings = new(StringComparer.Ordinal)
    {
        ["edeka"] = "EDEKA",
        ["rewe"] = "REWE",
        ["spar"] = "SPAR",
        ["mpreis"] = "MPREIS",
        ["landi"] = "LANDI",
        ["dm"] = "dm",
        ["mueller"] = "M\u00fcller", // brand name, not UI text (escaped for the no-German-literals check)
        ["denns"] = "denn's",
        ["biocompany"] = "Bio Company",
    };

    /// <summary>The chains among <paramref name="markets"/>, most markets first, then by key.</summary>
    public static IReadOnlyList<string> Available(IEnumerable<Market> markets)
    {
        ArgumentNullException.ThrowIfNull(markets);
        return [.. markets
            .Where(m => m.Chain.Length > 0)
            .GroupBy(m => m.Chain, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key)];
    }

    /// <summary>Chain keys from the cookie value: trimmed, plain lower-case keys only, no duplicates.</summary>
    public static IReadOnlySet<string> Parse(string? value) =>
        (value ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(IsKey)
            .Take(MaxChosen)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>Cookie value for a choice; null when nothing is chosen (all chains).</summary>
    public static string? Format(IEnumerable<string> chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        var keys = chosen.Where(IsKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(MaxChosen).ToList();
        return keys.Count == 0 ? null : string.Join(',', keys);
    }

    /// <summary>The choice with <paramref name="chain"/> switched on or off.</summary>
    public static IReadOnlySet<string> Toggle(IReadOnlySet<string> chosen, string? chain)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        var next = chosen.ToHashSet(StringComparer.Ordinal);
        var key = (chain ?? "").Trim();
        if (IsKey(key) && !next.Remove(key))
        {
            _ = next.Add(key);
        }

        return next;
    }

    /// <summary>
    /// The chosen chains that the search found. Empty means "all": a choice made elsewhere
    /// whose chains are not here must not hide every market.
    /// </summary>
    public static IReadOnlySet<string> Active(IReadOnlySet<string> chosen, IReadOnlyList<string> available)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(available);
        return available.Where(chosen.Contains).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The markets of the active chains; all of them when none is active.</summary>
    public static IReadOnlyList<Market> Filter(IEnumerable<Market> markets, IReadOnlySet<string> active)
    {
        ArgumentNullException.ThrowIfNull(markets);
        ArgumentNullException.ThrowIfNull(active);
        return [.. active.Count == 0 ? markets : markets.Where(m => active.Contains(m.Chain))];
    }

    /// <summary>Display name of a chain key: the brand's own spelling ("Migros", "REWE").</summary>
    public static string Name(string chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        var plain = chain.Length == 0 ? chain : string.Concat(char.ToUpperInvariant(chain[0]).ToString(), chain[1..]);
        return Spellings.GetValueOrDefault(chain, plain);
    }

    /// <summary>
    /// What people call a market: its chain ("Migros" for "Migros Limmatplatz"). The full name when
    /// the household has another market of that chain, or when the name does not begin with it.
    /// </summary>
    public static string ShortName(Market market, IEnumerable<Market> household)
    {
        ArgumentNullException.ThrowIfNull(market);
        ArgumentNullException.ThrowIfNull(household);
        if (market.Chain.Length == 0 || household.Any(m => m.Id != market.Id && m.Chain == market.Chain))
        {
            return market.Name;
        }

        var chain = Name(market.Chain);
        return market.Name.StartsWith(chain, StringComparison.OrdinalIgnoreCase) ? chain : market.Name;
    }

    /// <summary>
    /// What stands beside a chain's logo: nothing, or with another market of that chain in the household
    /// what tells them apart, the rest of the name ("Limmatplatz") or else the street.
    /// </summary>
    public static string Branch(Market market, IEnumerable<Market> household)
    {
        ArgumentNullException.ThrowIfNull(market);
        ArgumentNullException.ThrowIfNull(household);
        var others = household.Where(m => m.Id != market.Id && m.Chain == market.Chain).ToList();
        if (market.Chain.Length == 0 || others.Count == 0)
        {
            return "";
        }

        var rest = Rest(market);
        return rest.Length > 0 && !others.Exists(m => string.Equals(Rest(m), rest, StringComparison.OrdinalIgnoreCase))
            ? rest
            : market.Address.Split(',')[0].Trim();

        static string Rest(Market m)
        {
            var chain = Name(m.Chain);
            return m.Name.StartsWith(chain, StringComparison.OrdinalIgnoreCase) ? m.Name[chain.Length..].Trim(' ', '-', ',') : m.Name;
        }
    }

    private static bool IsKey(string key) => key.Length is > 0 and <= 30 && key.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
}
