using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Shopping.Currencies;

/// <summary>
/// The household's paid prices in its own currency, worked out once per request: what the pages read.
/// <see cref="ShoppingPriceStore"/> keeps what was really paid. File reads only.
/// </summary>
public sealed class PriceBook(ShoppingPriceStore prices, MarketStore markets, PlanSettingsStore settings, ExchangeRates rates, Texts texts)
{
    private readonly Lazy<(Purse Purse, IReadOnlyList<PaidPrice> Paid)> _read = new(() =>
    {
        var paid = prices.Stored();
        var purse = Purse.Of(settings.Get().Currency, texts.Language, markets.Favourites(), paid.Select(p => p.Currency), rates.Franc);
        return (purse, [.. paid.Select(purse.Convert)]);
    });

    /// <summary>The weekly budget in the household's currency, or null.</summary>
    public decimal? Budget
    {
        get
        {
            var stored = settings.Get();
            return stored is { WeeklyBudget: { } budget, BudgetCurrency: { } from } && Purse.Own is { } own && own != from
                ? decimal.Round(Purse.Convert(budget, from, own), 2)
                : stored.WeeklyBudget;
        }
    }

    /// <summary>The household's currencies.</summary>
    public Purse Purse => _read.Value.Purse;

    /// <summary>The price to show per item (<see cref="ShoppingPriceStore.All"/>).</summary>
    public IReadOnlyDictionary<string, PaidPrice> All(Market? market = null) =>
        ShoppingPriceStore.Last(_read.Value.Paid, market?.Name, MoneyAt(market));

    /// <summary>The same for sums and comparisons: without prices whose currency nobody knows.</summary>
    public IReadOnlyDictionary<string, PaidPrice> Counted(Market? market = null) =>
        ShoppingPriceStore.Last(_read.Value.Paid.Where(Purse.Counts), market?.Name, MoneyAt(market));

    /// <summary>Last prices at other markets (<see cref="ShoppingPriceStore.Elsewhere"/>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> Elsewhere(Market? market = null) =>
        ShoppingPriceStore.Others(_read.Value.Paid, market?.Name, money: MoneyAt(market));

    /// <summary>Every comparable price per item, newest first.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> ByItem() => ShoppingPriceStore.PerName(_read.Value.Paid.Where(Purse.Counts));

    /// <summary>What a section or list costs at a market, from <see cref="Counted"/>; how many of its lines have a price.</summary>
    public (decimal Sum, int Known, int Items) Cost(ShoppingSection section, Market? market) =>
        SectionCost.Of(Counted(market), section, market?.Name, MoneyAt(market));

    private static string? MoneyAt(Market? market) => market is null ? null : Abroad.MarketCountry.Currency(market);

    /// <summary>A sum in the household's currency as text, for <paramref name="market"/> in the money paid there.</summary>
    public string Text(decimal sum, Market? market = null) => Purse.Text(sum, texts.Language.Culture, market);

    /// <summary>A final price as text, per kilogram or litre when the packs differ: "9.98 CHF/kg".</summary>
    public string Text(decimal amount, string? unit) => Text(amount) + unit switch
    {
        PackSize.Grams => "/kg",
        PackSize.Millilitres => "/l",
        PackSize.Pieces => "/" + texts["Shopping.Prices.Piece"],
        _ => "",
    };

    /// <summary>What was paid, as text.</summary>
    public string Text(PaidPrice price) => Purse.PaidText(price, texts.Language.Culture);

    /// <summary>What was paid and, from another currency, what that is in the household's own: "1.99 € ≈ 1.84 CHF".</summary>
    public string Both(PaidPrice price) =>
        Purse.OwnText(price, texts.Language.Culture) is { } own ? $"{Text(price)} \u2248\u00a0{own}" : Text(price);
}
