using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>One bought item of a receipt: the name as printed and what it cost in total.</summary>
/// <param name="Name">Name as printed on the receipt ("M-Budget Vollmilch UHT 1l").</param>
/// <param name="Amount">Line total after discounts on that line, more than 0.</param>
/// <param name="Pack">
/// What the total bought, when the receipt prints it: the size in the name times the packs on
/// the line, or the weight of a weighed row; null otherwise.
/// </param>
public sealed record ReceiptLine(string Name, decimal Amount, PackSize? Pack = null);

/// <summary>What could be read from a receipt: the bought items, the chain and the date, if printed.</summary>
/// <param name="Lines">Bought items in receipt order; totals, payment, VAT, deposits and bags are left out.</param>
/// <param name="Chain">Chain key as in <see cref="MarketChains"/> ("migros", "coop"), when the header names one.</param>
/// <param name="Date">Date of the purchase, when the receipt prints one.</param>
/// <param name="Currency">ISO code, when the receipt names exactly one.</param>
/// <param name="PrintedTotal">What was to pay, when the receipt prints it.</param>
/// <param name="Time">Time of day as printed beside the date; with shop and day it tells one receipt from another.</param>
public sealed record ReceiptReading(IReadOnlyList<ReceiptLine> Lines, string? Chain, DateOnly? Date, string? Currency = null, decimal? PrintedTotal = null, string? Time = null)
{
    /// <summary>What the receipt came to: the printed total, else the sum of what was read.</summary>
    public decimal Total => PrintedTotal ?? Lines.Sum(l => l.Amount);
}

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
         "beleg", "zahlen", "gesamtbetrag", "gesamtsumme", "kasse", "filiale", "datum", "uhrzeit", "chf", "eur", "betrag", "saldo", "gutschein", "trinkgeld"];

    /// <summary>Words of the row that says what is to pay, and those that make it another sum.</summary>
    private static readonly HashSet<string> Totals = [with(StringComparer.OrdinalIgnoreCase), "summe", "total", "zahlen", "gesamtbetrag", "gesamtsumme"];

    private static readonly HashSet<string> OtherSums =
        [with(StringComparer.OrdinalIgnoreCase), "mwst", "ust", "steuer", "netto", "brutto", "rabatt", "punkte", "gespart", "ersparnis", "pfand", "leergut"];

    /// <summary>Lines that are bought but are not food: deposit, bags, empties.</summary>
    private static readonly HashSet<string> NotFood =
        [with(StringComparer.OrdinalIgnoreCase), "depot", "pfand", "leergut", "tragtasche", "tragetasche", "einkaufstasche", "sack", "t\u00FCte", "tuete", "geb\u00FChrensack", "gebuehrensack"];

    /// <summary>Words that mark a discount line, taken off the item above.</summary>
    private static readonly HashSet<string> Discounts =
        [with(StringComparer.OrdinalIgnoreCase), "rabatt", "aktion", "reduktion", "reduziert", "preisvorteil", "coupon", "abzug"];

    /// <summary>Longest row read; longer rows are not receipt lines (and would make the row pattern slow).</summary>
    public const int MaxRowLength = 200;

    /// <summary>
    /// Reads <paramref name="text"/>; an empty or unreadable text gives no lines. The chain is
    /// taken from the header only (rows before the first price), the date preferably from a row
    /// that also prints a time (the purchase stamp, not a "valid until" date of a coupon).
    /// </summary>
    public static ReceiptReading Read(string? text)
    {
        var raw = (text ?? "").Length > MaxLength ? text![..MaxLength] : text ?? "";
        var rows = raw.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        var lines = new List<ReceiptLine>();
        string? chain = null;
        decimal? printedTotal = null;
        DateOnly? firstDate = null;
        DateOnly? stampDate = null;
        string? stampTime = null;
        var header = true;
        int? discountTarget = null; // index of the item a discount right below may net into
        string? nameAbove = null; // a name-only row right above, for a weighed or quantity row
        foreach (var row in rows.Select(r => Spaces().Replace(r, " ").Trim()))
        {
            if (row.Length == 0)
            {
                continue;
            }

            if (row.Length > MaxRowLength)
            {
                nameAbove = null;
                continue;
            }

            if (DateOf(row) is { } date)
            {
                firstDate ??= date;
                if (stampDate is null && Time().Match(row) is { Success: true } time)
                {
                    (stampDate, stampTime) = (date, time.Value.Trim());
                }

            }

            var pendingName = nameAbove;
            nameAbove = null;
            if (Continuation(row) is { } total)
            {
                // "0.512 kg x 2.90 1.48" or "2 Stk x 1.19": the total belongs to the name row above.
                if (pendingName is not null && lines.Count < MaxLines)
                {
                    lines.Add(new ReceiptLine(pendingName, total, ContinuationPack(row, pendingName)));
                    discountTarget = lines.Count - 1;
                }

                continue;
            }

            if (ItemOf(Words(row).Any(Totals.Contains) ? CurrencyAtTheEnd().Replace(row, "") : row) is not { } item)
            {
                if (header)
                {
                    chain ??= ChainOf(row);
                }

                var nameWords = Words(row);
                nameAbove = nameWords.Count > 0 && !nameWords.Any(NotItems.Contains) && !nameWords.Any(NotFood.Contains)
                    && DateOf(row) is null && !Time().IsMatch(row) ? row : null;
                continue;
            }

            header = false;
            var words = Words(item.Name);
            if (words.Count == 0 || words.Any(NotItems.Contains) || words.Any(NotFood.Contains))
            {
                // Totals, deposit, empties, bags, vouchers: skipped, and a discount below them is not an item's.
                printedTotal ??= item.Amount > 0 && words.Any(Totals.Contains) && !words.Any(OtherSums.Contains) ? item.Amount : null;
                discountTarget = null;
                continue;
            }

            if (item.Amount < 0 || words.Any(Discounts.Contains))
            {
                // A discount nets into the item directly above; one that would make it free or negative is ignored.
                if (discountTarget is { } at && lines[at].Amount > Math.Abs(item.Amount))
                {
                    lines[at] = lines[at] with { Amount = lines[at].Amount - Math.Abs(item.Amount) };
                }

                continue;
            }

            if (lines.Count >= MaxLines)
            {
                discountTarget = null;
                continue;
            }

            lines.Add(item);
            discountTarget = lines.Count - 1;
        }

        return new ReceiptReading(lines, chain, stampDate ?? firstDate, Currencies.Currency.In(raw), printedTotal, stampTime);
    }

    /// <summary>
    /// The total of a weighed or quantity row printed under its item name ("0.512 kg x 2.90 1.48",
    /// "2 Stk x 1,19"): the printed total, or quantity times unit price; null for any other row.
    /// </summary>
    internal static decimal? Continuation(string row)
    {
        var match = ContinuationRow().Match(row);
        if (!match.Success
            || !decimal.TryParse(match.Groups["q"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var quantity)
            || !decimal.TryParse(match.Groups["unit"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var unit))
        {
            return null;
        }

        var total = match.Groups["total"].Success
            && decimal.TryParse(match.Groups["total"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var printed)
            ? printed
            : Math.Round(quantity * unit, 2, MidpointRounding.AwayFromZero);
        return total is > 0 and < PaidPrice.Max ? total : null;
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
            : new ReceiptLine(name, amount, PackSize.InName(name, Count(match.Groups["numbers"].Value, amount)));
    }

    /// <summary>
    /// Packs on an item row: "2 1.65 3.30" (quantity, unit price, total) is 2 when quantity times
    /// unit price gives the total; any other row is one pack.
    /// </summary>
    private static int Count(string numbers, decimal total)
    {
        var parts = numbers.Split([' ', 'x', '\u00D7'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count is > 1 and < 100
            && decimal.TryParse(parts[1].Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var unit)
            && Math.Abs((count * unit) - total) <= 0.01m
                ? count
                : 1;
    }

    /// <summary>
    /// The pack of a weighed or quantity row: the weight of "0.512 kg x 2.90", or the size in the
    /// name above times the pieces of "2 Stk x 1.19".
    /// </summary>
    private static PackSize? ContinuationPack(string row, string name)
    {
        var match = ContinuationRow().Match(row);
        var pieces = int.TryParse(match.Groups["q"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count is > 0 and < 100
            ? PackSize.InName(name, count)
            : null;
        return PackSize.Weighed(match.Groups["q"].Value, match.Groups["u"].Value) is { Unit: PackSize.Grams } weight ? weight : pieces;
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
    [GeneratedRegex(@"^(?<name>.*?[\p{L}].*?)(?<numbers>(?:\s+\d+(?:[.,]\d+)?(?:\s*[x×])?){0,3})\s+(?<price>-?\d{1,5}[.,]\d{2}-?|-?\d{1,5}\.–)(?:\s*[A-Za-z0-9*]{1,2})?$")]
    private static partial Regex ItemRow();

    // Quantity with an optional unit, "x", unit price, optional total and VAT code: "0.512 kg x 2.90 1.48 A", "2 Stk x 1,19".
    [GeneratedRegex(@"^(?<q>\d{1,4}(?:[.,]\d{1,3})?)\s*(?<u>kg|g|stk\.?|st\.?|pce?\.?)?\s*[x×]\s*(?<unit>\d{1,5}[.,]\d{2})(?:\s+(?<total>\d{1,5}[.,]\d{2}))?(?:\s*[A-Za-z0-9*]{1,2})?$", RegexOptions.IgnoreCase)]
    private static partial Regex ContinuationRow();

    [GeneratedRegex(@"(?<!\d)(?:[01]?\d|2[0-3]):[0-5]\d(?!\d)")]
    private static partial Regex Time();

    [GeneratedRegex(@"(?<!\d)(?<d>\d{1,2})\.(?<m>\d{1,2})\.(?<y>\d{4}|\d{2})(?!\d)")]
    private static partial Regex DottedDate();

    [GeneratedRegex(@"(?<!\d)(?<y>\d{4})-(?<m>\d{2})-(?<d>\d{2})(?!\d)")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"[^\p{L}]+")]
    private static partial Regex WordSplit();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\s*(?:\u20AC|EUR|CHF)$", RegexOptions.IgnoreCase)]
    private static partial Regex CurrencyAtTheEnd();

    [GeneratedRegex(@"[\s*#:.\-]+$")]
    private static partial Regex TrailingMarks();
}
