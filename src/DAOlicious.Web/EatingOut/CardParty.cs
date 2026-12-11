using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Who the allergy card is for (Marvin, 2026-12-10: in a restaurant you usually show your own
/// card). The choice lives in the address only and never changes "Today for".
/// </summary>
public static class CardParty
{
    /// <summary>
    /// The people on the card, the default person first, the rest in household order.
    /// Without a valid choice: <paramref name="origin"/> (the settings page that opened the
    /// card), else <paramref name="me"/> (the signed-in person), else
    /// <paramref name="todayFor"/> (an instance without accounts). A tapped person is added or
    /// removed; the last one stays.
    /// </summary>
    public static IReadOnlyList<PersonProfile> Choose(
        IReadOnlyList<PersonProfile> people,
        IEnumerable<string>? chosen,
        string? tapped,
        PersonProfile? origin,
        PersonProfile? me,
        IReadOnlyList<PersonProfile> todayFor)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(todayFor);
        var known = people.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var ids = (chosen ?? []).Where(known.Contains).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0)
        {
            ids = (origin ?? me) is { } start ? [start.Id] : [.. todayFor.Select(p => p.Id)];
        }

        if (tapped is not null && known.Contains(tapped) && !(ids.Remove(tapped) && ids.Count > 0))
        {
            // Added, or put back because it was the last one.
            ids.Add(tapped);
        }

        var first = (origin ?? me)?.Id;
        return [.. people.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id == first ? 0 : 1)];
    }
}
