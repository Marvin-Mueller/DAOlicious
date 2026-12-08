using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// What a recipe or a planned week would cost to shop for (ADR 0044): the sum of the
/// household's last paid prices of the items it would put on the shopping list, each item
/// once, as a whole pack. Lines usually at home (<see cref="ShoppingEntry.Basic"/>) are left
/// out; items without a price are counted, never estimated.
/// </summary>
/// <param name="Sum">Sum of the known last paid prices.</param>
/// <param name="Priced">Items with a price.</param>
/// <param name="Unpriced">Items without a price.</param>
/// <param name="BasicsLeftOut">Items left out because they are usually at home.</param>
public sealed record ShoppingCost(decimal Sum, int Priced, int Unpriced, int BasicsLeftOut)
{
    /// <summary>No price for any counted item: nothing to show.</summary>
    public bool NoPrices => Priced == 0;

    /// <summary>
    /// The sum is shown only when at least half of the counted items have a price, so a nearly
    /// empty price memory never passes off a cheap recipe ("too few prices" instead).
    /// </summary>
    public bool Estimable => Priced > 0 && Priced * 2 >= Priced + Unpriced;

    /// <summary>
    /// Cost of <paramref name="entries"/> (from <see cref="ShoppingList.FromRecipe"/> or
    /// <see cref="MealPlan.ShoppingEntries"/>) with the last paid <paramref name="prices"/>
    /// (<see cref="ShoppingPriceStore.All"/>). An item is a basic only when every entry of it is.
    /// </summary>
    public static ShoppingCost Of(IEnumerable<ShoppingEntry> entries, IReadOnlyDictionary<string, PaidPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(prices);
        var items = entries
            .Select(e => (Key: ShoppingPriceStore.Key(e.Name), e.Basic))
            .Where(e => e.Key.Length > 0)
            .GroupBy(e => e.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, Basic: g.All(e => e.Basic)))
            .ToList();
        var counted = items.Where(i => !i.Basic).Select(i => i.Key).ToList();
        var total = ShoppingPriceStore.Total(prices, counted);
        return new ShoppingCost(total.Sum, total.Known, total.Items - total.Known, items.Count - counted.Count);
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
        return [.. audience.People.Select(p => new ShoppingPerson(p.Name, p.Settings))];
    }

    /// <summary>Cost of one recipe for a party, the same lines "Add to shopping list" would add.</summary>
    public static ShoppingCost ForRecipe(
        RecipeDetail recipe, IReadOnlyList<ShoppingPerson> party, int? headcount, int? servings,
        IReadOnlyDictionary<string, PaidPrice> prices) =>
        Of(ShoppingList.FromRecipe(recipe, party, NoId, headcount, servings), prices);

    /// <summary>Ids are not needed for a sum.</summary>
    public static string NoId() => "";
}
