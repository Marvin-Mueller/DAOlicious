using System.Globalization;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Shopping.Currencies;

/// <summary>
/// Which money the household counts in and which a price was paid in. Most households have one
/// currency: then nothing is converted and no currency is named. Pure, no I/O.
/// </summary>
/// <param name="Own">The household's currency, or null when nothing points to one.</param>
/// <param name="Mixed">It pays in more than one currency.</param>
/// <param name="Rate">One euro in francs, with its day.</param>
/// <param name="Shops">Currency per market name; null when two markets of the name differ.</param>
public sealed record Purse(string? Own, bool Mixed, EuroRate Rate, IReadOnlyDictionary<string, string?> Shops)
{
    /// <summary>Works it out from the markets, the stored prices and the household's choice.</summary>
    /// <param name="chosen">The currency set by hand, or null.</param>
    /// <param name="language">The app language (a Swiss one means Switzerland).</param>
    /// <param name="markets">The favourite markets.</param>
    /// <param name="paid">Currencies stored with prices.</param>
    /// <param name="rate">The newest rate.</param>
    public static Purse Of(string? chosen, UiLanguage language, IReadOnlyList<Market> markets, IEnumerable<string?> paid, EuroRate rate)
    {
        ArgumentNullException.ThrowIfNull(markets);
        ArgumentNullException.ThrowIfNull(paid);
        var shops = markets.GroupBy(m => NameOf(m.Name), StringComparer.Ordinal).ToDictionary(g => g.Key, g => Same(g.Select(MarketCountry.Currency)), StringComparer.Ordinal);
        HashSet<string> used = [.. markets.Select(MarketCountry.Currency).Concat(paid).OfType<string>()];
        var own = Currency.Known(chosen)
            ?? (MarketCountry.Home(language, markets) == MarketCountry.Switzerland ? Currency.Franc : null)
            ?? (used.Contains(Currency.Euro) ? Currency.Euro : null);
        return new Purse(own, own is not null && used.Any(c => c != own), rate, shops);
    }

    /// <summary>What a price was paid in: noted with it, else certain from its market, else null.</summary>
    public string? CurrencyOf(PaidPrice price)
    {
        ArgumentNullException.ThrowIfNull(price);
        return price.Currency ?? (price.Market is { } name && Shops.TryGetValue(NameOf(name), out var currency) ? currency : null);
    }

    /// <summary>
    /// The price in the household's currency, with what was really paid in <see cref="PaidPrice.Paid"/>. As
    /// it is with one currency, or when nobody knows which one it was.
    /// </summary>
    public PaidPrice Convert(PaidPrice price) =>
        !Mixed || CurrencyOf(price) is not { } currency ? price
            : price with { Amount = Convert(price.Amount, currency, Own!), Currency = Own, Paid = new Money(price.Amount, currency) };

    /// <summary>Whether a price may go into a sum: with two currencies only when its own is known.</summary>
    public bool Counts(PaidPrice price) => !Mixed || CurrencyOf(price) is not null;

    /// <summary>An amount in another currency, not rounded.</summary>
    public decimal Convert(decimal amount, string from, string to) =>
        (from == to, to) switch
        {
            (true, _) => amount,
            (_, Currency.Franc) => amount * Rate.Euro,
            _ => amount / Rate.Euro,
        };

    /// <summary>
    /// A sum in the household's currency as text, for a market in the money paid there:
    /// "12.30", with two currencies "12.30 CHF" or "13.30 €".
    /// </summary>
    public string Text(decimal sum, CultureInfo culture, Market? market = null)
    {
        if (!Mixed)
        {
            return sum.ToString("0.00", culture);
        }

        var currency = (market is null ? null : MarketCountry.Currency(market)) ?? Own!;
        return new Money(Convert(sum, Own!, currency), currency).Text(culture);
    }

    /// <summary>What was paid, as text: "1.99 €" with two currencies, the bare number with one (or an unknown one).</summary>
    public static string PaidText(PaidPrice price, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(price);
        return price.Paid?.Text(culture) ?? price.Amount.ToString("0.00", culture);
    }

    /// <summary>The converted amount ("1.84 CHF") of a price paid in another currency, else null.</summary>
    public string? OwnText(PaidPrice price, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(price);
        return price.Paid is { } paid && paid.Currency != Own ? new Money(price.Amount, Own!).Text(culture) : null;
    }

    private static string NameOf(string name) => name.Trim().ToUpperInvariant();

    private static string? Same(IEnumerable<string?> currencies) => currencies.Distinct(StringComparer.Ordinal).ToList() is [var one] ? one : null;
}

/// <summary>An amount with its currency.</summary>
/// <param name="Amount">The amount.</param>
/// <param name="Currency">ISO code.</param>
public sealed record Money(decimal Amount, string Currency)
{
    /// <summary>"1.99 €", "2.40 CHF".</summary>
    public string Text(CultureInfo culture) => $"{Amount.ToString("0.00", culture)}\u00a0{Currencies.Currency.Symbol(Currency)}";
}
