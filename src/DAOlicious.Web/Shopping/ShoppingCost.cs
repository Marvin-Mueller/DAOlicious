using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// What a recipe or a planned week would cost to shop for (docs/features/budget.md): the sum of the
/// household's last paid prices of the items it would put on the shopping list, each item
/// once, as a whole pack, or as many packs as the lines need when the price knows its pack
/// size. Lines usually at home (<see cref="ShoppingEntry.Basic"/>) are left out;
/// items without a price are counted, never estimated.
/// </summary>
/// <param name="Sum">What shopping costs: the known last paid prices, times the packs needed.</param>
/// <param name="Priced">Items with a price.</param>
/// <param name="Unpriced">Items without a price.</param>
/// <param name="BasicsLeftOut">Items left out because they are usually at home.</param>
/// <param name="Used">
/// What the lines use of it: the used share of each pack where its size is known
/// (200 ml of a 1 l pack = a fifth of its price), the whole price otherwise.
/// </param>
/// <param name="Shared">Priced items whose used share is known (pack size and line amount in units that convert).</param>
/// <param name="Portions">Portions the lines are for (recipe page); null for a week.</param>
public sealed record ShoppingCost(
    decimal Sum, int Priced, int Unpriced, int BasicsLeftOut, decimal Used = 0, int Shared = 0, int? Portions = null)
{
    /// <summary>No price for any counted item: nothing to show.</summary>
    public bool NoPrices => Priced == 0;

    /// <summary>
    /// Cost per serving: what the lines use divided by the portions, shown only when
    /// the sum is shown and every priced item knows its used share, so the whole price of a
    /// pack is never passed off as part of a serving price. Null otherwise.
    /// </summary>
    public decimal? PerServing => Estimable && Portions is > 0 && Shared == Priced
        ? decimal.Round(Used / Portions.Value, 2, MidpointRounding.AwayFromZero)
        : null;

    /// <summary>
    /// The sum is shown only when at least half of the counted items have a price, so a nearly
    /// empty price memory never passes off a cheap recipe ("too few prices" instead).
    /// </summary>
    public bool Estimable => Priced > 0 && Priced * 2 >= Priced + Unpriced;

    /// <summary>
    /// Cost of <paramref name="entries"/> (from <see cref="ShoppingList.FromRecipe"/> or
    /// <see cref="MealPlan.ShoppingEntries"/>) with the last paid <paramref name="prices"/>
    /// (<see cref="ShoppingPriceStore.All"/>). An item is a basic only when every entry of it is; left-out lines cost nothing.
    /// </summary>
    public static ShoppingCost Of(IEnumerable<ShoppingEntry> entries, IReadOnlyDictionary<string, PaidPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(prices);
        var items = ShoppingList.Bought(entries)
            .Select(e => (Key: ShoppingPriceStore.Key(e.Name), Entry: e))
            .Where(e => e.Key.Length > 0)
            .GroupBy(e => e.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, Basic: g.All(e => e.Entry.Basic), Needed: Needed(g.Select(e => e.Entry))))
            .ToList();
        var counted = items.Where(i => !i.Basic).ToList();
        decimal sum = 0, used = 0;
        var priced = 0;
        var shared = 0;
        foreach (var (key, _, needed) in counted)
        {
            if (ShoppingPriceStore.For(prices, key) is not { } price)
            {
                continue;
            }

            priced++;
            sum += price.Amount * Packs(price, needed);
            if (needed is not null && price.Pack?.Share(needed) is { } share)
            {
                shared++;
                used += decimal.Round(share * price.Amount, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                used += price.Amount;
            }
        }

        return new ShoppingCost(sum, priced, counted.Count - priced, items.Count - counted.Count, used, shared);
    }

    /// <summary>How many whole packs of a price are bought for what is needed; one when the sizes do not say.</summary>
    public static decimal Packs(PaidPrice price, PackSize? needed)
    {
        ArgumentNullException.ThrowIfNull(price);
        return needed is not null && price.Pack?.Share(needed) is { } share ? Math.Max(1, Math.Ceiling(share - 0.01m)) : 1;
    }

    /// <summary>What the entries of one item need together in base units; null when one has no amount or the units differ.</summary>
    private static PackSize? Needed(IEnumerable<ShoppingEntry> entries)
    {
        var sizes = entries.Select(e => PackSize.OfLine(e.Amount, e.Unit)).ToList();
        return sizes.Count > 0 && sizes.All(s => s is not null) && sizes.Select(s => s!.Unit).Distinct(StringComparer.Ordinal).Count() == 1
            ? new PackSize(sizes.Sum(s => s!.Amount), sizes[0]!.Unit)
            : null;
    }

    /// <summary>Cost of one recipe for "Today for", the same lines "Add to shopping list" adds.</summary>
    public static ShoppingCost ForRecipe(
        RecipeDetail recipe, Profiles.ActiveAudience audience, int? servings, IReadOnlyDictionary<string, PaidPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return ForRecipe(recipe, Party(audience), audience.Headcount, servings, prices);
    }

    /// <summary>The people of "Today for" as the shopping list sees them.</summary>
    public static IReadOnlyList<ShoppingPerson> Party(Profiles.ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return [.. audience.People.Select(p => new ShoppingPerson(p.Name, p.Settings, PortionFactors.Default.For(p)))];
    }

    /// <summary>Cost of one recipe for a party, the same lines "Add to shopping list" would add.</summary>
    public static ShoppingCost ForRecipe(
        RecipeDetail recipe, IReadOnlyList<ShoppingPerson> party, int? headcount, int? servings,
        IReadOnlyDictionary<string, PaidPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        // The lines are scaled to the headcount; unscaled they serve the recipe's (or the household's) servings.
        var portions = headcount is > 0 && (servings ?? recipe.Servings) is > 0 ? headcount : servings ?? recipe.Servings;
        return Of(ShoppingList.FromRecipe(recipe, party, NoId, headcount, servings), prices) with { Portions = portions };
    }

    /// <summary>Ids are not needed for a sum.</summary>
    public static string NoId() => "";
}
