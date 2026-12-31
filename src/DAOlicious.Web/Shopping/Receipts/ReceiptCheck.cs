using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>
/// The check step between a receipt and the noted prices (ADR 0030): which list items to
/// show, which market to preselect, and the date the prices are noted with. Pure helpers.
/// </summary>
public static class ReceiptCheck
{
    /// <summary>Page of the receipt check.</summary>
    public const string PagePath = "/shopping/receipt";

    /// <summary>Form field that marks a post from the receipt check.</summary>
    public const string Marker = "beleg";

    /// <summary>Oldest receipt accepted; older dates fall back to today (typo or wrong year).</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(400);

    /// <summary>The items a receipt is matched to: the ticked-off lines, or all lines when none is ticked off yet.</summary>
    public static IReadOnlyList<ShoppingLine> Items(IReadOnlyList<ShoppingLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var done = lines.Where(l => l.Done).ToList();
        return done.Count > 0 ? done : lines;
    }

    /// <summary>
    /// The market to preselect: the trip's market when the receipt names no other chain, otherwise
    /// the favourite of the receipt's chain with the most trips. A receipt without a chain and a
    /// trip without a market mean the usual market; null when none fits.
    /// </summary>
    public static Market? Preselect(
        IReadOnlyList<Market> favourites, Market? trip, string? chain, IReadOnlyDictionary<string, int>? tripDays = null)
    {
        ArgumentNullException.ThrowIfNull(favourites);
        var likely = string.IsNullOrEmpty(chain)
            ? MarketTrip.Usual(favourites, tripDays)
            : favourites.Where(m => m.Chain == chain).MaxBy(m => tripDays?.GetValueOrDefault(m.Id) ?? 0);
        return trip is not null && (string.IsNullOrEmpty(chain) || trip.Chain == chain) ? trip : likely;
    }

    /// <summary>
    /// Value of a receipt line in the "which line is it?" choice: the amount (invariant), its pack
    /// (only when the line prints one) and the printed name, so the save can take the price, its
    /// pack and remember the line without a stored draft. A line without a pack keeps the old
    /// <c>amount|name</c> value, so pages loaded before an update still post a known value.
    /// </summary>
    public static string SourceValue(ReceiptLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var amount = line.Amount.ToString("0.00", CultureInfo.InvariantCulture);
        return line.Pack is { } pack ? $"{amount}|{pack.Invariant()}|{line.Name}" : $"{amount}|{line.Name}";
    }

    /// <summary>
    /// Reads a value of <see cref="SourceValue"/> back; null for empty or tampered input. The
    /// amount is checked like a typed price, the pack like <see cref="PackSize.Parse"/>, the name
    /// only by length (it is only folded to words). A value without the pack part ("1.40|Milch",
    /// a page loaded before an update) still reads, without a pack.
    /// </summary>
    public static ReceiptLine? ParseSource(string? value)
    {
        var bar = value?.IndexOf('|', StringComparison.Ordinal) ?? -1;
        if (bar <= 0 || !PaidPrice.TryParse(value![..bar], out var amount))
        {
            return null;
        }

        var rest = value[(bar + 1)..];
        var second = rest.IndexOf('|', StringComparison.Ordinal);
        PackSize? pack = null;
        if (second >= 0 && (second == 0 || PackSize.Parse(rest[..second]) is not null))
        {
            pack = PackSize.Parse(rest[..second]);
            rest = rest[(second + 1)..];
        }

        var name = rest.Trim();
        return name.Length is > 0 and <= 200 ? new ReceiptLine(name, amount, pack) : null;
    }

    /// <summary>
    /// The prices and aliases of a posted receipt check: a row whose price field is empty takes the
    /// amount of the line picked for it; every picked line is an alias for its item. A row's pack
    /// is the picked line's, else the one of the line matched for it (<c>Pack</c>). Rows
    /// without a pick pass through unchanged.
    /// </summary>
    public static (List<(string? Name, string? Amount, PackSize? Pack)> Prices, List<(string? Text, string? Item)> Aliases) Picked(
        IReadOnlyList<(string? Name, string? Amount, string? Source, string? Pack)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var prices = new List<(string?, string?, PackSize?)>(rows.Count);
        var aliases = new List<(string?, string?)>();
        foreach (var (name, amount, source, pack) in rows)
        {
            if (ParseSource(source) is { } line && !string.IsNullOrWhiteSpace(name))
            {
                aliases.Add((line.Name, name));
                prices.Add((name, string.IsNullOrWhiteSpace(amount) ? line.Amount.ToString("0.00", CultureInfo.InvariantCulture) : amount, line.Pack));
            }
            else
            {
                prices.Add((name, amount, PackSize.Parse(pack)));
            }
        }

        return (prices, aliases);
    }

    /// <summary>
    /// The products to keep from a posted receipt check: for each row whose index the
    /// person ticked in <paramref name="keep"/>, the item and the printed name of its receipt line,
    /// the matched one (<c>Line</c>) or else the one picked for it (<c>Source</c>). Rows without a
    /// line, unknown or repeated indices and overlong names are skipped.
    /// </summary>
    public static IReadOnlyList<(string Item, string Product)> Kept(
        IReadOnlyList<(string? Name, string? Line, string? Source)> rows, IEnumerable<string?> keep)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(keep);
        var kept = new List<(string, string)>();
        var seen = new HashSet<int>();
        foreach (var value in keep)
        {
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var i) || i >= rows.Count || !seen.Add(i))
            {
                continue;
            }

            var (name, line, source) = rows[i];
            var product = string.IsNullOrWhiteSpace(line) ? ParseSource(source)?.Name : line.Trim();
            if (!string.IsNullOrWhiteSpace(name) && product is { Length: > 0 and <= ShoppingProductStore.MaxProductLength })
            {
                kept.Add((name, product));
            }
        }

        return kept;
    }

    /// <summary>
    /// When a price from the receipt counts as paid: noon (UTC) of the confirmed date; today,
    /// an unreadable date, one in the future or one older than <see cref="MaxAge"/> give <paramref name="now"/>.
    /// </summary>
    public static DateTimeOffset At(string? date, DateTimeOffset now)
    {
        if (Parse(date) is not { } day)
        {
            return now;
        }

        var at = new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        return day >= DateOnly.FromDateTime(now.UtcDateTime) || at < now - MaxAge ? now : at;
    }

    /// <summary>The confirmed date, or null when it is unreadable, in the future or older than <see cref="MaxAge"/>.</summary>
    public static DateOnly? Day(string? date, DateOnly today) =>
        Parse(date) is { } day && day <= today && today.DayNumber - day.DayNumber <= MaxAge.TotalDays ? day : null;

    private static DateOnly? Parse(string? date) =>
        DateOnly.TryParseExact(date?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
}
