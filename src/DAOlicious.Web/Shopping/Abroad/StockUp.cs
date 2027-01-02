using DAOlicious.Data;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>Several packs of something the household buys regularly, worth taking along from this shop.</summary>
/// <param name="Key">Merge key of the item.</param>
/// <param name="Name">Its name on the list.</param>
/// <param name="Department">Its store department.</param>
/// <param name="Market">The shop abroad.</param>
/// <param name="Packs">How many packs.</param>
/// <param name="Size">What they come to together.</param>
/// <param name="Weeks">How long they last at the household's pace.</param>
/// <param name="Freeze">It keeps only in the freezer.</param>
/// <param name="Gap">How much lower the price is than at home.</param>
public sealed record StockSuggestion(
    string Key, string Name, string Department, Market Market, int Packs, PackSize Size, int Weeks, bool Freeze, PriceGap Gap)
{
    /// <summary>The line for the shopping list.</summary>
    public ShoppingEntry ToEntry(string id, string? addedBy)
    {
        var (amount, unit) = Shown(Size);
        return new ShoppingEntry(id, Name, amount, unit, null, [], false, null, null, false, AddedBy: addedBy,
            Batch: StockBatch.Of(Packs), Department: Department, MarketId: Market.Id);
    }

    /// <summary>The amount as people write it: "4 kg", "750 g", "6".</summary>
    internal static (double Amount, string? Unit) Shown(PackSize size) => size switch
    {
        { Unit: PackSize.Pieces } => ((double)size.Amount, null),
        { Amount: >= 1000, Unit: PackSize.Grams } => ((double)(size.Amount / 1000), "kg"),
        { Amount: >= 1000 } => ((double)(size.Amount / 1000), "l"),
        _ => ((double)size.Amount, size.Unit),
    };
}

/// <summary>
/// What to buy ahead on a trip abroad (docs/features/shopping-abroad.md, stage 4): only what the household buys
/// regularly anyway, keeps long enough and is cheaper there by its own paid prices, and only as much as it
/// uses up in time and the limits leave room for. Without the size of a pack nothing is suggested, because then
/// neither allowance nor sum could be told. Pure, no I/O.
/// </summary>
public static class StockUp
{
    /// <summary>At most this far ahead: plans, tastes and prices change, and the cupboard is small.</summary>
    private const int MaxDays = 60;

    /// <summary>More packs than this nobody carries, more rows than this nobody reads.</summary>
    private const int MaxPacks = 6, MaxRows = 3;

    private const int DaysPerMonth = 30;

    /// <summary>The suggestions for the trip, the biggest saving first.</summary>
    public static IReadOnlyList<StockSuggestion> For(
        IReadOnlyList<BuyingHabit> habits, IReadOnlyList<ShoppingLine> open, IReadOnlyList<PantryItem> pantry, IReadOnlyList<Market> trip,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, FinalPrices final, StockFoods foods, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(habits);
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(final);
        ArgumentNullException.ThrowIfNull(foods);
        var abroad = trip.Where(final.IsAbroad).ToList();
        if (abroad.Count == 0)
        {
            return [];
        }

        var found = habits
            .Select(h => foods.Of(h.Name) is { } food ? Best(h, food, open, pantry, abroad, prices, final, today) : null)
            .OfType<Candidate>()
            .OrderByDescending(c => c.Saving)
            .ThenBy(c => c.Habit.Key, StringComparer.Ordinal);
        var room = final.Room();
        List<StockSuggestion> result = [];
        foreach (var candidate in found)
        {
            if (result.Count < MaxRows && Fit(candidate, final, ref room) is { } fits)
            {
                result.Add(fits);
            }
        }

        return result;
    }

    private static Candidate? Best(
        BuyingHabit habit, StockFood food, IReadOnlyList<ShoppingLine> open, IReadOnlyList<PantryItem> pantry, List<Market> abroad,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, FinalPrices final, DateOnly today)
    {
        var line = open.FirstOrDefault(l => l.Key == habit.Key);
        // Ticked off, it is in the trolley. An amount somebody wrote or a recipe needs stays as it is, and so does a name with its own ("Reis 1 kg").
        if (line is { Done: true } or { Quantity.Length: > 0 } or { Recipes.Count: > 0 } || LineSize.Of(habit.Name) is not null
            || !prices.TryGetValue(ShoppingPriceStore.Key(habit.Name), out var paid))
        {
            return null;
        }

        var days = Math.Min(MaxDays, food.Months * DaysPerMonth / 2);
        var atHome = pantry.FirstOrDefault(p => p.Key == habit.Key);
        return abroad
            .Where(m => line?.MarketId is null || line.MarketId == m.Id)
            .Select(m => (Market: m, Price: paid.FirstOrDefault(p => ShoppingPriceStore.IsFrom(p, m.Name, MarketCountry.Currency(m)))))
            .Where(x => x.Price?.Pack is not null)
            .Select(x => (x.Market, Price: x.Price!, Gap: final.AgainstHome(x.Price!, paid)))
            .Where(x => x.Gap is not null)
            .OrderByDescending(x => x.Gap!.Percent)
            .Select(x => Ahead(habit, days, today, atHome, x.Price.Pack!) is var (packs, rhythm)
                ? new Candidate(habit, food, x.Market, x.Price, x.Gap!, rhythm, Math.Min(MaxPacks, packs))
                : null)
            .FirstOrDefault(c => c?.Packs > 1);
    }

    /// <summary>
    /// Packs that make sense beside what is at home: what somebody counted there, else what the purchases say, and
    /// then a row without a usable amount stands for at least one.
    /// </summary>
    private static (int Packs, int Rhythm)? Ahead(BuyingHabit habit, int days, DateOnly today, PantryItem? row, PackSize pack)
    {
        var sizes = row?.Amounts.Select(a => PackSize.OfLine(a.Amount, a.Unit)).ToList() ?? [];
        if (sizes.Count > 0 && sizes.TrueForAll(s => s?.Unit == pack.Unit))
        {
            return BuyingHabits.Ahead(habit, days, today, (int)(sizes.Sum(s => s!.Amount) / pack.Amount));
        }

        var bought = BuyingHabits.Ahead(habit, days, today);
        return row is not null && BuyingHabits.Ahead(habit, days, today, 1) is { } one && one.Packs < bought?.Packs ? one : bought;
    }

    /// <summary>As many packs as the limits leave room for; fewer than two are no stock.</summary>
    private static StockSuggestion? Fit(Candidate candidate, FinalPrices final, ref BorderRoom room)
    {
        var (habit, food, market, price, gap, rhythm, most) = candidate;
        for (var packs = most; packs > 1; packs--)
        {
            var size = price.Pack! with { Amount = price.Pack.Amount * packs };
            var (amount, unit) = StockSuggestion.Shown(size);
            var text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{amount} {unit}").TrimEnd();
            var line = new ShoppingLine(habit.Key, habit.Name, text, [], [], false, [], false, Department: habit.Department);
            // Counted in pieces, nobody knows how much of an allowance it takes.
            var trial = room.Copy();
            if (!(unit is null && final.GroupOf(line) is not null) && trial.Take(line, market, null, price))
            {
                room = trial;
                return new StockSuggestion(habit.Key, habit.Name, habit.Department, market, packs, size, Math.Max(1, rhythm * packs / 7), food.Freeze, gap);
            }
        }

        return null;
    }

    private sealed record Candidate(BuyingHabit Habit, StockFood Food, Market Market, PaidPrice Price, PriceGap Gap, int Rhythm, int Packs)
    {
        public decimal Saving => Price.Amount * Packs * Gap.Percent;
    }
}
