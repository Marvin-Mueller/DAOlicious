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
}
