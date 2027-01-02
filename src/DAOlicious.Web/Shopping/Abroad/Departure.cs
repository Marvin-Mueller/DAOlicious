using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// What to take along before a trip to shops with export slips to redeem (docs/features/shopping-abroad.md, stage 3c).
/// The day is the household's usual one at such a shop, or the day a trip there was started. Stored data only, so the
/// start page and the daily reminder say the same.
/// </summary>
public sealed class Departure(
    ShoppingListStore list, MarketStore markets, MarketWalkOrderStore walks, ExportSlipStore slips, BorderTripStore trips,
    AudienceResolver audiences)
{
    /// <summary>What to take along today or tomorrow, whichever comes first; null when no such trip is near or all is packed.</summary>
    public TakeLine? Next()
    {
        var today = audiences.Today();
        return On(today) ?? On(today.AddDays(1));
    }

    /// <summary>What to take along on that day; null when nothing is left to pack.</summary>
    public TakeLine? On(DateOnly day)
    {
        var shops = slips.All()
            .Where(s => s is { Earns: true, Waits: true, Digital: false } && s.Day < audiences.Today())
            .Select(s => s.MarketId)
            .Except(markets.Favourites().Where(m => PublicHolidays.Closes(m, day)).Select(m => m.Id))
            .ToHashSet(StringComparer.Ordinal);
        if (shops.Count == 0 || !GoesTo(shops, day))
        {
            return null;
        }

        var items = TakeAlong.For(list.GetAll());
        var packed = TakeAlong.Packed(trips.Get(), TakeAlong.Since(audiences));
        return items.All(packed.Contains) ? null : new TakeLine(day, items, packed);
    }

    private bool GoesTo(HashSet<string> shops, DateOnly day)
    {
        var today = audiences.Today();
        if (day == today)
        {
            // The first line is in the basket there: too late to pack. Bread from the baker at home says nothing yet,
            // but a tick without a chosen market can be from there.
            var ticks = walks.TickTimesAt([.. shops, ""]);
            if (ticks.Any(at => audiences.LocalDate(at) == today))
            {
                return false;
            }

            // A trip started today says where it goes, and so does one chosen the evening before that nobody has
            // shopped on yet; a market that simply stays chosen after yesterday's shopping says nothing.
            if (list.TripStartedAt() is { } start
                && ShoppingMarketEndpoints.TripMarkets(list, markets.Favourites()) is { Count: > 0 } trip
                && (audiences.LocalDate(start) == today
                    || (audiences.LocalDate(start) == today.AddDays(-1)
                        && !walks.TickTimesAt([.. trip.Select(m => m.Id), ""]).Any(at => at >= start))))
            {
                return trip.Any(m => shops.Contains(m.Id));
            }
        }

        return ShoppingDay.Usual(walks.TickTimesAt(shops).Select(audiences.LocalDate), today) == day.DayOfWeek;
    }
}
