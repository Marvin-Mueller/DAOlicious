using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>One bought item of a receipt: the name as printed and what it cost in total.</summary>
/// <param name="Name">Name as printed on the receipt ("M-Budget Vollmilch UHT 1l").</param>
/// <param name="Amount">Line total after discounts on that line, more than 0.</param>
public sealed record ReceiptLine(string Name, decimal Amount);

/// <summary>What could be read from a receipt: the bought items, the chain and the date, if printed.</summary>
/// <param name="Lines">Bought items in receipt order; totals, payment, VAT, deposits and bags are left out.</param>
/// <param name="Chain">Chain key as in <see cref="MarketChains"/> ("migros", "coop"), when the header names one.</param>
/// <param name="Date">Date of the purchase, when the receipt prints one.</param>
public sealed record ReceiptReading(IReadOnlyList<ReceiptLine> Lines, string? Chain, DateOnly? Date);

/// <summary>
/// Reads the text of a receipt (pasted from a chain's app or a text PDF, ADR 0030) into item
/// lines: a line that ends in a price ("Vollmilch UHT 1l   2   1.65   3.30 A") is an item, the
/// last price is its total; a negative price or a discount line ("Aktion -0.50") is taken off
/// the item above. Heuristic and pure: no I/O, the same text always gives the same result.
/// Nothing of the text is kept; only the checked prices are saved later.
/// </summary>
public static partial class ReceiptText
{
    /// <summary>Longest text read (a long supermarket receipt is about 6 000 characters).</summary>
    public const int MaxLength = 20_000;

    /// <summary>Most item lines read from one receipt.</summary>
    public const int MaxLines = 200;

    /// <summary>Chains recognised in the header, keys as in <see cref="MarketChains"/>.</summary>
    private static readonly HashSet<string> Chains =
        [with(StringComparer.OrdinalIgnoreCase), "migros", "coop", "denner", "aldi", "lidl", "volg", "spar", "landi", "manor", "globus", "edeka", "rewe", "penny", "netto", "kaufland", "billa", "hofer", "mpreis"];

    /// <summary>Words of lines that are not a bought item: totals, payment, VAT, loyalty, change.</summary>
    private static readonly HashSet<string> NotItems =
        [with(StringComparer.OrdinalIgnoreCase), "total", "summe", "zwischensumme", "subtotal", "zahlung", "bezahlt", "r\u00FCckgeld", "rueckgeld",
         "wechselgeld", "gegeben", "mwst", "ust", "steuer", "netto", "brutto", "karte", "kartenzahlung", "twint",
         "maestro", "visa", "mastercard", "debit", "postfinance", "cumulus", "supercard", "payback", "punkte", "bon",
         "beleg", "kasse", "filiale", "datum", "uhrzeit", "chf", "eur", "betrag", "saldo", "gutschein", "trinkgeld"];

    /// <summary>Lines that are bought but are not food: deposit, bags, empties.</summary>
    private static readonly HashSet<string> NotFood =
        [with(StringComparer.OrdinalIgnoreCase), "depot", "pfand", "leergut", "tragtasche", "tragetasche", "einkaufstasche", "sack", "t\u00FCte", "tuete", "geb\u00FChrensack", "gebuehrensack"];

    /// <summary>Words that mark a discount line, taken off the item above.</summary>
    private static readonly HashSet<string> Discounts =
        [with(StringComparer.OrdinalIgnoreCase), "rabatt", "aktion", "reduktion", "reduziert", "preisvorteil", "coupon", "abzug"];

    /// <summary>Reads <paramref name="text"/>; an empty or unreadable text gives no lines.</summary>
    public static ReceiptReading Read(string? text)
    {
        var raw = (text ?? "").Length > MaxLength ? text![..MaxLength] : text ?? "";
        var rows = raw.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        var lines = new List<ReceiptLine>();
        string? chain = null;
        DateOnly? date = null;
        foreach (var row in rows.Select(r => Spaces().Replace(r, " ").Trim()))
        {
            if (row.Length == 0)
            {
                continue;
            }

            chain ??= ChainOf(row);
            date ??= DateOf(row);
            if (lines.Count >= MaxLines || ItemOf(row) is not { } item)
            {
                continue;
            }

            var words = Words(item.Name);
            if (item.Amount < 0 || words.Any(Discounts.Contains))
            {
                // A discount nets into the item above; one that would make it free or negative is ignored.
                if (lines.Count > 0 && lines[^1].Amount > Math.Abs(item.Amount))
                {
                    lines[^1] = lines[^1] with { Amount = lines[^1].Amount - Math.Abs(item.Amount) };
                }

                continue;
            }

            if (words.Count == 0 || words.Any(NotItems.Contains) || words.Any(NotFood.Contains))
            {
                continue;
            }

            lines.Add(item);
        }

        return new ReceiptReading(lines, chain, date);
    }

    /// <summary>The item of one row: the text before the numbers and the last price; null when the row has no price.</summary>
    internal static ReceiptLine? ItemOf(string row)
    {
        var match = ItemRow().Match(row);
        if (!match.Success)
        {
            return null;
        }

        var name = TrailingMarks().Replace(match.Groups["name"].Value, "").Trim();
        var number = match.Groups["price"].Value.Replace(',', '.').Replace(".–", ".00", StringComparison.Ordinal);
        if (number.EndsWith('-', StringComparison.Ordinal))
        {
            number = "-" + number.TrimEnd('-'); // "0.50-": discount printed with a trailing sign
        }

        return name.Length == 0 || !name.Any(char.IsLetter)
            || !decimal.TryParse(number, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            || amount == 0 || Math.Abs(amount) >= PaidPrice.Max
            ? null
            : new ReceiptLine(name, amount);
    }

    /// <summary>Chain key when <paramref name="row"/> names one as a word ("Migros Zürich HB", "COOP").</summary>
    internal static string? ChainOf(string row)
    {
        var words = Words(row);
        return words.FirstOrDefault(Chains.Contains) is { } word
            ? Chains.First(c => string.Equals(c, word, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    /// <summary>A printed date ("08.12.2026", "8.12.26", "2026-12-08"), or null.</summary>
    internal static DateOnly? DateOf(string row)
    {
        var dotted = DottedDate().Match(row);
        if (dotted.Success)
        {
            var year = int.Parse(dotted.Groups["y"].Value, CultureInfo.InvariantCulture);
            year += year < 100 ? 2000 : 0;
            return Valid(year, dotted.Groups["m"].Value, dotted.Groups["d"].Value);
        }

        var iso = IsoDate().Match(row);
        return iso.Success ? Valid(int.Parse(iso.Groups["y"].Value, CultureInfo.InvariantCulture), iso.Groups["m"].Value, iso.Groups["d"].Value) : null;
    }

    private static DateOnly? Valid(int year, string month, string day) =>
        DateOnly.TryParseExact($"{year:D4}-{int.Parse(month, CultureInfo.InvariantCulture):D2}-{int.Parse(day, CultureInfo.InvariantCulture):D2}",
            "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static List<string> Words(string text) =>
        [.. WordSplit().Split(text).Where(w => w.Length > 0)];

    // Name (sizes glued to their number, "1kg", stay in it), then optional quantity and unit price, then the line total with an
    // optional VAT code ("A", "1", "*") at the end. The total may carry a sign ("-0.50", "0.50-").
    [GeneratedRegex(@"^(?<name>.*?[\p{L}].*?)(?:\s+\d+(?:[.,]\d+)?(?:\s*[x×])?){0,3}\s+(?<price>-?\d{1,5}[.,]\d{2}-?|-?\d{1,5}\.–)(?:\s*[A-Za-z0-9*]{1,2})?$")]
    private static partial Regex ItemRow();

    [GeneratedRegex(@"(?<!\d)(?<d>\d{1,2})\.(?<m>\d{1,2})\.(?<y>\d{4}|\d{2})(?!\d)")]
    private static partial Regex DottedDate();

    [GeneratedRegex(@"(?<!\d)(?<y>\d{4})-(?<m>\d{2})-(?<d>\d{2})(?!\d)")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"[^\p{L}]+")]
    private static partial Regex WordSplit();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[\s*#:.\-]+$")]
    private static partial Regex TrailingMarks();
}
