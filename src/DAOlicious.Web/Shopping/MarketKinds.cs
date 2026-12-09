namespace DAOlicious.Web.Shopping;

/// <summary>
/// The kind of a shop (wish 48e): supermarket, drugstore or organic shop, so the chain chips
/// can be grouped and suggestions (48c) can send lactose-free and free-from items to a
/// drugstore or organic shop on the trip. The ingest writes it per market from its chain list
/// (<c>ingest/daolicious_ingest/markets.py</c>, <c>kind_of</c>); files and favourites from before
/// it existed fall back to the same split by chain key here. Pure, no I/O.
/// </summary>
public static class MarketKinds
{
    /// <summary>A supermarket (every chain not listed otherwise).</summary>
    public const string Supermarket = "supermarket";

    /// <summary>A drugstore (OSM shop=chemist: dm, Mueller, Rossmann, Budni).</summary>
    public const string Drugstore = "drugstore";

    /// <summary>An organic shop chain (Alnatura, denn's, Bio Company).</summary>
    public const string Organic = "organic";

    /// <summary>The kinds in the order they are shown: where most is bought first.</summary>
    public static readonly IReadOnlyList<string> Order = [Supermarket, Drugstore, Organic];

    /// <summary>Drugstore chains, for markets stored before the ingest wrote "kind" (keep in step with markets.py).</summary>
    private static readonly HashSet<string> DrugstoreChains = new(["dm", "mueller", "rossmann", "budni"], StringComparer.Ordinal);

    /// <summary>Organic shop chains, the same fallback.</summary>
    private static readonly HashSet<string> OrganicChains = new(["alnatura", "denns", "biocompany"], StringComparer.Ordinal);

    /// <summary>The kind of a market: as stored when known, else from its chain key.</summary>
    public static string Of(Market market)
    {
        ArgumentNullException.ThrowIfNull(market);
        return market.Kind is { } kind && Order.Contains(kind) ? kind : OfChain(market.Chain);
    }

    /// <summary>The kind of a chain key when nothing is stored.</summary>
    public static string OfChain(string? chain) => (chain ?? "") switch
    {
        var c when DrugstoreChains.Contains(c) => Drugstore,
        var c when OrganicChains.Contains(c) => Organic,
        _ => Supermarket,
    };

    /// <summary>
    /// The chains grouped by the kind of their markets, kinds in <see cref="Order"/>, chains
    /// in the given order inside a kind. A chain whose markets disagree goes by its first market.
    /// </summary>
    public static IReadOnlyList<(string Kind, IReadOnlyList<string> Chains)> Group(IReadOnlyList<string> chains, IEnumerable<Market> markets)
    {
        ArgumentNullException.ThrowIfNull(chains);
        ArgumentNullException.ThrowIfNull(markets);
        var kindOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var market in markets)
        {
            _ = kindOf.TryAdd(market.Chain, Of(market));
        }

        return [.. Order
            .Select(kind => (Kind: kind, Chains: (IReadOnlyList<string>)[.. chains.Where(c => kindOf.GetValueOrDefault(c, OfChain(c)) == kind)]))
            .Where(g => g.Chains.Count > 0)];
    }
}
