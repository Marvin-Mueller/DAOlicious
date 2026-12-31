using System.Globalization;
using System.Text.Json.Serialization;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping.Currencies;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// What the household last paid for an item, noted by hand after shopping. Not a price comparison and no shop data (live prices are rejected,
/// docs/product/rejected.md).
/// </summary>
/// <param name="Item">Normalised item name (<see cref="ShoppingPriceStore.Key"/>); one entry per item and market.</param>
/// <param name="Name">Item name as shown on the list when it was noted.</param>
/// <param name="Amount">Amount paid, more than 0 and below <see cref="Max"/>, two decimals.</param>
/// <param name="Market">Name of the market of the trip, if one was chosen.</param>
/// <param name="At">When it was noted.</param>
/// <param name="Pack">What the amount bought, when the receipt printed it; null when typed by hand or unknown.</param>
/// <param name="Currency">ISO code of what it was paid in; null when it was not certain (<see cref="Purse.CurrencyOf"/>).</param>
public sealed record PaidPrice(
    string Item, string Name, decimal Amount, string? Market, DateTimeOffset At, PackSize? Pack = null, string? Currency = null)
{
    /// <summary>What was really paid when <see cref="Amount"/> was converted (<see cref="Purse.Convert(PaidPrice)"/>); never stored.</summary>
    [JsonIgnore]
    public Money? Paid { get; init; }

    /// <summary>Upper bound of a plausible single price (anything larger is a typo).</summary>
    public const decimal Max = 10_000m;

    /// <summary>
    /// Reads a typed amount: "2.40", "2,40", "2.–", "3" or with a currency ("CHF 2.40", "2,40 €").
    /// Returns false for empty, zero, negative, too large or unreadable input.
    /// </summary>
    public static bool TryParse(string? text, out decimal amount)
    {
        amount = 0;
        var clean = new string([.. (text ?? "").Where(c => char.IsDigit(c) || c is '.' or ',')]);
        if (clean.Length == 0 || clean.Count(c => c is '.' or ',') > 1)
        {
            return false;
        }

        clean = clean.Replace(',', '.').TrimEnd('.');
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            || value <= 0 || value >= Max)
        {
            return false;
        }

        amount = decimal.Round(value, 2, MidpointRounding.AwayFromZero);
        return amount > 0;
    }
}

/// <summary>
/// Last paid prices per item and market in <c>shopping-prices.json</c> next to the profiles
/// (also in the backup and the export). Kept across trips: clearing the list does not clear
/// them. A trip at Coop shows the Coop price, not the one last paid at Migros.
/// Runtime path: file reads and writes only.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class ShoppingPriceStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles.</summary>
    public const string FileName = "shopping-prices.json";

    /// <summary>Most entries (item and market) kept; the oldest go first.</summary>
    public const int MaxItems = 1000;

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<PaidPrice> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>Normalised item name: trimmed, single spaces, case folded.</summary>
    public static string Key(string? name) =>
        string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToUpperInvariant();

    /// <summary>
    /// The price to show per normalised item name: the one last paid at
    /// <paramref name="market"/> (the current trip's market) when there is one, otherwise the
    /// one last paid anywhere. Its <see cref="PaidPrice.Market"/> says where it was paid.
    /// </summary>
    public IReadOnlyDictionary<string, PaidPrice> All(string? market = null)
    {
        lock (_gate)
        {
            return Last(Load(), market);
        }
    }

    /// <summary>Everything stored, newest first per write.</summary>
    public IReadOnlyList<PaidPrice> Stored()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary><see cref="All"/> over given prices.</summary>
    public static IReadOnlyDictionary<string, PaidPrice> Last(IEnumerable<PaidPrice> prices, string? market, string? money = null) =>
        PerItem.Pick(prices, p => p.Item, g => Preferred(g, market, money));

    /// <summary>
    /// For comparison next to the shown price: per normalised item name the last prices paid at
    /// other named markets than the one <see cref="All"/> shows for <paramref name="market"/>,
    /// newest first, at most <paramref name="max"/>. Items without another market are left out.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> Elsewhere(string? market = null, int max = 2)
    {
        lock (_gate)
        {
            return Others(Load(), market, max);
        }
    }

    /// <summary><see cref="Elsewhere"/> over given prices.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> Others(IEnumerable<PaidPrice> prices, string? market, int max = 2, string? money = null)
    {
        ArgumentNullException.ThrowIfNull(prices);
        var result = new Dictionary<string, IReadOnlyList<PaidPrice>>(StringComparer.Ordinal);
        foreach (var group in prices.GroupBy(p => p.Item, StringComparer.Ordinal))
        {
            var shown = Preferred(group, market, money);
            List<PaidPrice> others = [.. group
                .Where(p => !string.IsNullOrWhiteSpace(p.Market) && !IsFrom(p, shown.Market, MoneyOf(shown)))
                .OrderByDescending(p => p.At)
                .DistinctBy(p => (p.Market!.Trim().ToUpperInvariant(), MoneyOf(p)))
                .Take(max)];
            if (others.Count > 0)
            {
                result[group.Key] = others;
            }
        }

        return result;
    }

    /// <summary>Every stored price per normalised item name (one per market), newest first; for the market suggestions (48c).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> ByItem()
    {
        lock (_gate)
        {
            return PerName(Load());
        }
    }

    /// <summary><see cref="ByItem"/> over given prices.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> PerName(IEnumerable<PaidPrice> prices) =>
        prices.GroupBy(p => p.Item, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PaidPrice>)[.. g.OrderByDescending(p => p.At)], StringComparer.Ordinal);

    /// <summary>Same market (case-insensitive) or, both unset, no market.</summary>
    public static bool SameMarket(string? a, string? b) =>
        string.Equals(a?.Trim() ?? "", b?.Trim() ?? "", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a price was paid at this market: its name and, where both are known, the money paid
    /// there, because a "Lidl" on each side of the border is two shops.
    /// </summary>
    public static bool IsFrom(PaidPrice price, string? market, string? money)
    {
        ArgumentNullException.ThrowIfNull(price);
        return SameMarket(price.Market, market) && (money is null || MoneyOf(price) is not { } paid || paid == money);
    }

    private static string? MoneyOf(PaidPrice price) => price.Paid?.Currency ?? price.Currency;

    private static PaidPrice Preferred(IEnumerable<PaidPrice> prices, string? market, string? money)
    {
        var newestFirst = prices.OrderByDescending(p => p.At).ToList();
        return (string.IsNullOrWhiteSpace(market) ? null : newestFirst.FirstOrDefault(p => IsFrom(p, market, money)))
            ?? newestFirst[0];
    }

    /// <summary>
    /// The price to prefill in "Note prices" with <paramref name="tripMarket"/> chosen: only one
    /// paid at that market (without a trip market the last one anywhere), so saving the form
    /// never notes another market's price as this market's. A fallback from elsewhere is null
    /// here and only shown as a placeholder.
    /// </summary>
    public static PaidPrice? Prefill(PaidPrice? last, string? tripMarket) =>
        last is not null && (string.IsNullOrWhiteSpace(tripMarket) || SameMarket(last.Market, tripMarket)) ? last : null;

    /// <summary>The last paid price of an item, or null.</summary>
    public static PaidPrice? For(IReadOnlyDictionary<string, PaidPrice> prices, string? name) =>
        prices is not null && prices.TryGetValue(Key(name), out var price) ? price : null;

    /// <summary>
    /// Sum of the last paid prices of <paramref name="names"/> (each item once), how many of
    /// them have a price and, with a trip <paramref name="market"/>, how many of those were paid
    /// at another market (the fallback of <see cref="All"/>); the "together" line under the noted
    /// prices says so, rather than passing a mixed sum off as this market's.
    /// </summary>
    public static (decimal Sum, int Known, int Items, int Elsewhere) Total(
        IReadOnlyDictionary<string, PaidPrice> prices, IEnumerable<string> names, string? market = null, string? money = null)
    {
        ArgumentNullException.ThrowIfNull(names);
        var items = names.Select(Key).Where(k => k.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        var known = items.Select(k => For(prices, k)).OfType<PaidPrice>().ToList();
        var elsewhere = string.IsNullOrWhiteSpace(market) ? 0 : known.Count(p => !IsFrom(p, market, money));
        return (known.Sum(p => p.Amount), known.Count, items.Count, elsewhere);
    }

    /// <summary>
    /// Notes the amounts typed after a trip or checked from a receipt (<paramref name="at"/> is
    /// then the receipt's date); lines with an empty or unreadable amount are skipped. Returns
    /// how many prices were noted (an older one than the stored price of the same market is not).
    /// </summary>
    public int Note(IEnumerable<(string? Name, string? Amount)> typed, string? market, DateTimeOffset at, string? currency = null)
    {
        ArgumentNullException.ThrowIfNull(typed);
        return Note(typed.Select(t => (t.Name, t.Amount, (PackSize?)null)), market, at, currency);
    }

    /// <summary>As <see cref="Note(IEnumerable{ValueTuple{string, string}}, string?, DateTimeOffset, string?)"/>, with the pack each amount bought (from a receipt).</summary>
    /// <param name="typed">Item, amount as typed and pack.</param>
    /// <param name="market">Where it was paid.</param>
    /// <param name="at">When it was paid.</param>
    /// <param name="currency">What is paid with there, when certain; a currency typed with an amount wins.</param>
    public int Note(IEnumerable<(string? Name, string? Amount, PackSize? Pack)> typed, string? market, DateTimeOffset at, string? currency = null)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var noted = new List<PaidPrice>();
        foreach (var (name, text, pack) in typed)
        {
            var key = Key(name);
            if (key.Length == 0 || key.Length > ShoppingListStore.MaxNameLength || !PaidPrice.TryParse(text, out var amount))
            {
                continue;
            }

            noted.Add(new PaidPrice(key, name!.Trim(), amount, string.IsNullOrWhiteSpace(market) ? null : market.Trim(), at, pack, Currencies.Currency.In(text) ?? currency));
        }

        if (noted.Count == 0)
        {
            return 0;
        }

        int count;
        lock (_gate)
        {
            // One entry per item and market: a new price replaces only the one of the same market,
            // and only when it is not from an earlier day (a receipt from last week does not undo
            // today's price; a receipt of today does correct a price typed by hand today).
            var stored = Load();
            var latest = noted.GroupBy(p => p.Item, StringComparer.Ordinal).Select(g => g.Last())
                .Where(p => !stored.Any(old => SameShop(p, old) && Day(old.At) > Day(p.At)))
                .ToList();
            count = latest.Count;
            var kept = stored.Where(old => !latest.Any(p => SameShop(p, old)));
            _file.Save([.. latest.Concat(kept).OrderByDescending(p => p.At).ThenBy(p => p.Item, StringComparer.Ordinal).Take(MaxItems)]);
        }

        return count;
    }

    /// <summary>The same item at the same market; a "Lidl" on each side of the border is two.</summary>
    private static bool SameShop(PaidPrice a, PaidPrice b) =>
        a.Item == b.Item && SameMarket(a.Market, b.Market) && (a.Currency is null || b.Currency is null || a.Currency == b.Currency);

    /// <summary>The rows for the history; the currency tells two shops of one name across the border apart, as in <see cref="SameShop"/>.</summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<PaidPrice>(
        "prices", _gate, Load, p => p.Item + "\t" + (p.Market ?? "").Trim().ToUpperInvariant() + (p.Currency is null ? "" : "\t" + p.Currency),
        rows => _file.Save([.. rows.OrderByDescending(p => p.At).ThenBy(p => p.Item, StringComparer.Ordinal)]));

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);

    private List<PaidPrice> Load() =>
        [.. (_file.Load(p => p is { Item.Length: > 0, Name.Length: > 0 } && p.Amount > 0) ?? [])
            .Select(p => p.Pack is { Amount: > 0 and <= PackSize.Max, Unit: PackSize.Grams or PackSize.Millilitres or PackSize.Pieces } ? p : p with { Pack = null })
            .Select(p => p.Currency is null ? p : p with { Currency = Currencies.Currency.Known(p.Currency) })];
}
