using System.Globalization;
using System.Text;
using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>One remembered order of a person: which visit, which day, what, and the answer.</summary>
public sealed record RememberedOrder(string VisitId, DateOnly On, string Dish, bool? Tolerated);

/// <summary>
/// What one person of the party had at a place, grouped as the detail page shows it:
/// "did not go well" first, then "went well", then "not answered yet"; each newest first.
/// </summary>
public sealed record PersonMemory(
    PersonProfile Person,
    IReadOnlyList<RememberedOrder> NotTolerated,
    IReadOnlyList<RememberedOrder> Tolerated,
    IReadOnlyList<RememberedOrder> Open)
{
    /// <summary>True when the person has no order at this place.</summary>
    public bool IsEmpty => NotTolerated.Count + Tolerated.Count + Open.Count == 0;
}

/// <summary>The list row's line for the party: answered orders, tolerated ones, not tolerated ones.</summary>
public sealed record RestaurantSummary(int Answered, int Tolerated, int NotTolerated);

/// <summary>A matching earlier order of a menu dish: who had it and how it went.</summary>
public sealed record LastTime(PersonProfile Person, bool Tolerated);

/// <summary>An order of yesterday's visit that the Today card asks about: where, whose and what.</summary>
public sealed record OwedAnswer(Restaurant Restaurant, string VisitId, PersonProfile Person, string Dish);

/// <summary>
/// Pure read model of the restaurant memory (docs/features/restaurant-memory.md point 2): only the
/// people of the current "Today for" party, only what the household itself answered. No score,
/// no recommendation, no I/O.
/// </summary>
public static class RestaurantMemory
{
    /// <summary>Per person of the party, in the party's order, their orders at the place.</summary>
    public static IReadOnlyList<PersonMemory> For(Restaurant restaurant, IReadOnlyList<PersonProfile> party)
    {
        ArgumentNullException.ThrowIfNull(restaurant);
        ArgumentNullException.ThrowIfNull(party);
        return [.. party.Select(person =>
        {
            var orders = OrdersOf(restaurant, person.Id).ToList();
            return new PersonMemory(
                person,
                [.. orders.Where(o => o.Tolerated == false)],
                [.. orders.Where(o => o.Tolerated == true)],
                [.. orders.Where(o => o.Tolerated is null)]);
        })];
    }

    /// <summary>Counts the party's answered orders at the place for the list row.</summary>
    public static RestaurantSummary Summary(Restaurant restaurant, IReadOnlyList<PersonProfile> party)
    {
        ArgumentNullException.ThrowIfNull(restaurant);
        ArgumentNullException.ThrowIfNull(party);
        var answers = party.SelectMany(p => OrdersOf(restaurant, p.Id)).Where(o => o.Tolerated is not null).ToList();
        return new RestaurantSummary(answers.Count, answers.Count(o => o.Tolerated == true), answers.Count(o => o.Tolerated == false));
    }

    /// <summary>
    /// The newest answered order per person of the party whose dish is the same as
    /// <paramref name="dish"/> (case, accents and outer spaces ignored; no partial match).
    /// </summary>
    public static IReadOnlyList<LastTime> LastTimes(Restaurant restaurant, string dish, IReadOnlyList<PersonProfile> party)
    {
        ArgumentNullException.ThrowIfNull(restaurant);
        ArgumentNullException.ThrowIfNull(party);
        var key = DishKey(dish);
        return key.Length == 0
            ? []
            : [.. party
                .Select(p => (Person: p, Order: OrdersOf(restaurant, p.Id).FirstOrDefault(o => o.Tolerated is not null && DishKey(o.Dish) == key)))
                .Where(x => x.Order is not null)
                .Select(x => new LastTime(x.Person, x.Order!.Tolerated!.Value))];
    }

    /// <summary>
    /// The party's unanswered orders of yesterday's visits, for "Tolerated it?" on the Today card
    /// the next morning: restaurant by restaurant as given, people in the party's order. Older open
    /// orders stay on the restaurant's page only, so the card never collects a backlog.
    /// </summary>
    public static IReadOnlyList<OwedAnswer> AskToday(IReadOnlyList<Restaurant> restaurants, IReadOnlyList<PersonProfile> party, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(restaurants);
        ArgumentNullException.ThrowIfNull(party);
        var yesterday = today.AddDays(-1);
        return [.. from restaurant in restaurants
                   where !restaurant.Deleted
                   from visit in restaurant.Visits
                   where visit.On == yesterday
                   from person in party
                   from order in visit.Orders
                   where order.PersonId == person.Id && order.Tolerated is null
                   select new OwedAnswer(restaurant, visit.Id, person, order.Dish)];
    }

    /// <summary>Comparable form of a dish name: trimmed, single spaces, lower case, without accents.</summary>
    public static string DishKey(string? dish)
    {
        var text = string.Join(' ', (dish ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        {
            _ = builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Orders of one person, newest visit first.</summary>
    private static IEnumerable<RememberedOrder> OrdersOf(Restaurant restaurant, string personId) =>
        restaurant.Visits
            .OrderByDescending(v => v.On)
            .SelectMany(v => v.Orders.Where(o => o.PersonId == personId).Select(o => new RememberedOrder(v.Id, v.On, o.Dish, o.Tolerated)));
}
