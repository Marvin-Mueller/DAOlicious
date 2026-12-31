using System.Globalization;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Http.Headers;

namespace DAOlicious.Web.Cookbooks;

/// <summary>A printer that binds the cookbook's PDF from one copy (docs/features/printed-cookbook.md, "Ordering").</summary>
/// <param name="Name">Its name.</param>
/// <param name="Address">Where the order starts. Never a link that pays anyone for it.</param>
/// <param name="Currency">Currency of its prices.</param>
/// <param name="Price">What a thin A4 hardcover in colour costs; null where only the order says it.</param>
/// <param name="Shipping">Shipping of one copy; null where the price includes it.</param>
/// <param name="MinPages">Fewest pages it takes.</param>
/// <param name="MaxPages">Most pages it takes.</param>
public sealed record BookPrinter(string Name, Uri Address, string Currency, int? Price, decimal? Shipping, int MinPages, int MaxPages)
{
    /// <summary>Euro.</summary>
    public const string Euro = "€";

    /// <summary>Swiss franc.</summary>
    public const string Franc = "CHF";

    /// <summary>It sends the book across a border, where customs may charge for it.</summary>
    public bool Abroad { get; init; }

    /// <summary>Its website has a tool for the cover; without one the household needs a file of its own.</summary>
    public bool CoverOnline { get; init; } = true;

    /// <summary>An amount in its currency, as written where that currency is used: "CHF 5.90", "2,95 €".</summary>
    public string Amount(decimal amount, CultureInfo culture)
    {
        var text = amount.ToString(amount == decimal.Truncate(amount) ? "0" : "0.00", Currency == Franc ? CultureInfo.InvariantCulture : culture);
        return Currency == Franc ? $"{Franc} {text}" : $"{text} {Currency}";
    }
}

/// <summary>The printers of a country, the suggested one first.</summary>
/// <param name="Country">Its name.</param>
/// <param name="Printers">The printers.</param>
public sealed record BookPrinters(TextRef Country, IReadOnlyList<BookPrinter> Printers)
{
    /// <summary>Read on the printers' own pages on 2026-12-25, like the rest. It fills a shorter book up with blank pages by itself.</summary>
    private static readonly BookPrinter Epubli = new("epubli", new("https://www.epubli.com/buch/kochbuch-drucken"), BookPrinter.Euro, 18, 2.95m, 1, 980);
    private static readonly BookPrinter Viaprinto = new("viaprinto", new("https://www.viaprinto.de/hardcover-buch-drucken"), BookPrinter.Euro, null, null, 28, 300) { CoverOnline = false };

    private static readonly BookPrinters Switzerland = new(new TextRef("Cookbook.Order.Switzerland"),
    [
        new("Bookfactory", new("https://pdf-to-book.bookfactory.ch/de"), BookPrinter.Franc, 34, 5.90m, 16, 400),
        Epubli with { Shipping = 9.95m, Abroad = true },
    ]);

    private static readonly BookPrinters Germany = new(new TextRef("Cookbook.Order.Germany"), [Epubli, Viaprinto]);

    /// <summary>The printers for whoever asks: those of their country, or of every country when the device does not tell.</summary>
    /// <param name="language">The language the app is shown in.</param>
    /// <param name="headers">The request's headers: phones name their region with the language ("de-CH").</param>
    /// <param name="pages">Pages of the book; printers that cannot bind that many stay out.</param>
    public static IReadOnlyList<BookPrinters> For(UiLanguage language, RequestHeaders? headers, int pages)
    {
        ArgumentNullException.ThrowIfNull(language);
        var regions = (headers?.AcceptLanguage ?? []).Select(l => l.Value.ToString()).Prepend(language.Code);
        IReadOnlyList<BookPrinters> shown = regions.Select(CountryOf).FirstOrDefault(c => c is not null) is { } own ? [own] : [Switzerland, Germany];
        return [.. shown.Select(c => c with { Printers = [.. c.Printers.Where(p => p.MinPages <= pages && pages <= p.MaxPages)] })];
    }

    private static BookPrinters? CountryOf(string tag) => tag.Split('-') switch
    {
        ["gsw", ..] or [.., "CH"] => Switzerland,
        [.., "DE"] => Germany,
        _ => null,
    };
}
