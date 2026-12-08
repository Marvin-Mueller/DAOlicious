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
    public const string PagePath = "/einkauf/beleg";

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
    /// the first favourite of the receipt's chain (the trip's one first); null when none fits.
    /// </summary>
    public static Market? Preselect(IReadOnlyList<Market> favourites, Market? trip, string? chain)
    {
        ArgumentNullException.ThrowIfNull(favourites);
        return string.IsNullOrEmpty(chain) || trip?.Chain == chain ? trip : favourites.FirstOrDefault(m => m.Chain == chain);
    }

    /// <summary>
    /// When a price from the receipt counts as paid: noon (UTC) of the confirmed date; today,
    /// an unreadable date, one in the future or one older than <see cref="MaxAge"/> give <paramref name="now"/>.
    /// </summary>
    public static DateTimeOffset At(string? date, DateTimeOffset now)
    {
        if (!DateOnly.TryParseExact(date?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return now;
        }

        var at = new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        return day >= DateOnly.FromDateTime(now.UtcDateTime) || at < now - MaxAge ? now : at;
    }
}
