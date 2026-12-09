using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Shopping;

/// <summary>How a person of a split shows while shopping together (docs/features/shopping-together.md).</summary>
public static class TogetherNames
{
    /// <summary>
    /// "Du" for this device's person (<paramref name="me"/>), else the person's name; an id that
    /// is no longer a person of the household shows as it is.
    /// </summary>
    public static string Of(string personId, string? me, IReadOnlyList<PersonProfile> people, string you)
    {
        ArgumentNullException.ThrowIfNull(people);
        return personId == me ? you : people.FirstOrDefault(p => p.Id == personId)?.Name ?? personId;
    }

    /// <summary>
    /// Who goes to each market of the trip (<paramref name="trip"/>) while the household shops
    /// together by market (42c), as <see cref="Of"/> names them; empty without such a split. The
    /// list page works this out once for all its market sections.
    /// </summary>
    public static IReadOnlyDictionary<string, string> MarketOwners(
        ShoppingTogether? split, IEnumerable<string> trip, string? me, IReadOnlyList<PersonProfile> people, string you)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(people);
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        if (split is not { ByMarket: true } byMarket)
        {
            return owners;
        }

        foreach (var market in trip.Distinct(StringComparer.Ordinal))
        {
            if (ShoppingSplit.MarketOwner(byMarket.Parts, market) is { } person)
            {
                owners[market] = Of(person, me, people, you);
            }
        }

        return owners;
    }
}
